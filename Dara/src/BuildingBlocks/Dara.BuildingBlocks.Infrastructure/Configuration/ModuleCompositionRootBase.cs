using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Logging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Mediation.Decorators;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Messaging.Retention;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.BuildingBlocks.Infrastructure.Processing.DomainEvents;
using Dara.BuildingBlocks.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Configuration;

// the services of one module in a container of its own; the host adds the module to its services with
// AddModule<TModule> of the api (the module interface per host scope and the hosted services of the module) and
// disposes the root at shutdown
public abstract class ModuleCompositionRootBase : IModuleCompositionRoot, IDisposable
{
    private IServiceProvider _services = null!;

    // the configuration the host gives to Initialize; set before any Configure method runs
    protected IConfiguration Configuration { get; private set; } = null!;

    // Modules:<Module> of the configuration, the settings of this module only (its options, Messaging)
    protected IConfiguration ModuleSection => Configuration.GetSection($"Modules:{this.GetModuleName()}");

    public IServiceScope CreateScope()
    {
        if(_services == null)
            throw  new InvalidOperationException($"{GetType().FullName} is not initialized.");

        return _services.CreateScope();
    }

    public AsyncServiceScope CreateAsyncScope()
    {
        if(_services == null)
            throw  new InvalidOperationException($"{GetType().FullName} is not initialized.");

        return _services.CreateAsyncScope();
    }

    // disposes the container of the module with its workers and singletons; the container holds the root as an
    // instance, so it does not dispose the root back
    public async ValueTask DisposeAsync()
    {
        if (_services is IAsyncDisposable services)
            await services.DisposeAsync();
    }

    public void Dispose()
    {
        if (_services is IDisposable services)
            services.Dispose();
    }

    public void Initialize(IConfiguration configuration, IEventBus eventBus, IRelationGraphBuilder graphBuilder)
    {
        Configuration = configuration;
        IServiceCollection services = new ServiceCollection();

        ModuleReferencesConfiguration.ModuleReferencesConfigurationBuilder referencesBuilder = new();
        ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder dataAccessBuilder = new();
        ModuleMediationConfiguration.ModuleMediationConfigurationBuilder mediationBuilder = new();
        ModuleProcessingConfiguration.ModuleProcessingConfigurationBuilder processingBuilder = new();
        ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder messagingBuilder = new();

        ConfigureReferences(referencesBuilder);
        ConfigureDataAccess(dataAccessBuilder);
        ConfigureMediation(mediationBuilder);
        ConfigureProcessing(processingBuilder);
        ConfigureMessaging(messagingBuilder);
        ReadMessagingSettings(messagingBuilder);

        var references = referencesBuilder.Build();
        var dataAccess = dataAccessBuilder.Build();
        var mediation = mediationBuilder.Build();
        var processing = processingBuilder.Build();
        var messaging = messagingBuilder.Build();

        // the database of the module, none keeps its state in memory
        var connectionString = ModuleConnectionStrings.Of(configuration, this.GetModuleName());

        ModuleMediationVisitor mediationVisitor = new(references,services);
        ModuleDataAccessVisitor dataAccessVisitor = new(references,services, connectionString);
        ModuleProcessingVisitor processingVisitor = new(references,services);
        ModuleMessagingVisitor messagingVisitor = new(references,services);

        dataAccess.Accept(dataAccessVisitor);
        mediation.Accept(mediationVisitor);
        processing.Accept(processingVisitor);
        messaging.Accept(messagingVisitor);

        ConfigureRelations(graphBuilder);
        ConfigureServices(services);

        var moduleDeclaration = references.InfrastructureAssembly.GetFirstImplementationOfType(references.DeclaredModuleInterface.Value);
        services.AddScoped(moduleDeclaration.Interface,moduleDeclaration.Implementation);

        services.AddLogging(e =>
        {
            e.ClearProviders();
            e.AddProvider(new ModuleLoggerProvider(this.GetModuleName()));
            // on SQL Server ef logs every command at Information; its warnings and errors stay
            e.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        });

        var declaredHandlers = references.ApplicationAssembly.GetImplementationsOfOpenGeneric(typeof(IIntegrationEventHandler<>));
        var inboxMap = new BiDictionary<Type, string>();
        foreach (var handler in declaredHandlers)
        {
            var eventType = handler.Interface.GenericTypeArguments[0];
            inboxMap.Add(eventType, eventType.Name);

            var eventTypeKey = Activator.CreateInstance(typeof(TypeKey<>).MakeGenericType(eventType)) as ITypeKey<IIntegrationEvent>;

            eventTypeKey!.ExecuteGenericAction(new InboxWriterIntegrationEventRegistrator(references.CompositionRoot,eventBus));
        }

        services.AddSingleton<IInboxMessagesTypeMapper>(new InboxMessagesTypeMapper(inboxMap));

        services.AddSingleton(eventBus);
        services.AddSingleton(references.CompositionRoot);

        _services = services.BuildServiceProvider();

        using (var scope = CreateScope())
        {
            OnServiceProviderCreated(scope.ServiceProvider);
        }
    }

    // Messaging of the configuration (shared by every module), then Modules:<Module>:Messaging (only what differs),
    // override what the module set in ConfigureMessaging; a missing key keeps the value before it
    private void ReadMessagingSettings(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder)
    {
        ReadMessagingSection(builder, Configuration.GetSection("Messaging"));
        ReadMessagingSection(builder, ModuleSection.GetSection("Messaging"));
    }

    // retry changes only with both of its delays in the same section, its limit of attempts there is optional;
    // retention changes only with its three times in the same section
    private static void ReadMessagingSection(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder, IConfiguration section)
    {
        if (section.GetValue<int?>(nameof(ModuleMessagingConfiguration.BatchSize)) is { } batchSize)
            builder.WithBatchSize(batchSize);
        if (section.GetValue<TimeSpan?>(nameof(ModuleMessagingConfiguration.IdleTimeout)) is { } idleTimeout)
            builder.WithIdleTimeout(idleTimeout);
        if (section.GetValue<int?>(nameof(ModuleMessagingConfiguration.InternalCommandsParallelism)) is { } parallelism)
            builder.WithInternalCommandsParallelism(parallelism);
        if (section.GetValue<int?>(nameof(ModuleMessagingConfiguration.InternalCommandsLookahead)) is { } lookahead)
            builder.WithInternalCommandsLookahead(lookahead);
        if (section.GetValue<TimeSpan?>("Retry:BaseDelay") is { } baseDelay && section.GetValue<TimeSpan?>("Retry:MaxDelay") is { } maxDelay)
            builder.WithRetry(new RetryPolicy(baseDelay, maxDelay, section.GetValue<int?>("Retry:MaxAttempts") ?? RetryPolicy.DefaultMaxAttempts));
        if (section.GetValue<TimeSpan?>("Retention:Processed") is { } processed && section.GetValue<TimeSpan?>("Retention:Inbox") is { } inbox
            && section.GetValue<TimeSpan?>("Retention:Interval") is { } interval)
            builder.WithRetention(new RetentionPolicy(processed, inbox, interval));
        if (section.GetSection(nameof(ModuleMessagingConfiguration.ConcurrencyLimits)).Get<Dictionary<string, int>>() is { Count: > 0 } limits)
            builder.WithConcurrencyLimits(limits);
    }

    class InboxWriterIntegrationEventRegistrator(IModuleCompositionRoot compositionRoot, IEventBus eventBus) : ITypeKeyAction<IIntegrationEvent>
    {
        public void Execute<TType>(ITypeKey<IIntegrationEvent> typeKey) where TType : IIntegrationEvent
        {
            var handler = new InboxWriterIntegrationEventHandler<TType>(compositionRoot);
            eventBus.Subscribe(handler);
        }
    }

    protected virtual void OnServiceProviderCreated(IServiceProvider serviceProvider)
    {
    }

    // the resources of the module with their relations and permissions; runs before ConfigureServices
    protected abstract void ConfigureRelations(IRelationGraphBuilder graphBuilder);

    // services of the module that the standard configuration does not register
    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    protected abstract void ConfigureReferences(ModuleReferencesConfiguration.ModuleReferencesConfigurationBuilder builder);

    protected abstract void ConfigureDataAccess(ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder builder);

    protected abstract void ConfigureMediation(ModuleMediationConfiguration.ModuleMediationConfigurationBuilder builder);

    protected abstract void ConfigureProcessing(ModuleProcessingConfiguration.ModuleProcessingConfigurationBuilder builder);

    protected abstract void ConfigureMessaging(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder);

    protected void AddStandardDataAccess<TContext>(ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder builder) where TContext : DbContext, IReadModel
    {
        builder
            .WithUnitOfWork(ITypeKey<UnitOfWork>.Instance)
            .WithReadModel(ITypeKey<TContext>.Instance)
            .WithModuleContext(ITypeKey<TContext>.Instance);
    }

    protected void AddStandardMediation(ModuleMediationConfiguration.ModuleMediationConfigurationBuilder builder)
    {
        builder
            .ConfigureMediationOpenTypes(e => e
                .Add(typeof(ICommandHandler<>))
                .Add(typeof(ICommandHandler<,>))
                .Add(typeof(IQueryHandler<,>))
                .Add(typeof(IDomainEventHandler<>))
                .Add(typeof(IDomainEventNotificationHandler<>))
                .Add(typeof(IIntegrationEventHandler<>)))
            .ConfigureTypeWiseDecorators(e => e
                .Add(typeof(CommandHandlerUnitOfWorkDecorator<,>))
                .Add(typeof(CommandHandlerUnitOfWorkDecorator<>)))
            .WithHandlersResolver(ITypeKey<HandlersResolver>.Instance);
    }

    // commands and domain events inside one transaction of the module
    protected void AddStandardProcessing(ModuleProcessingConfiguration.ModuleProcessingConfigurationBuilder builder)
    {
        builder
            .WithCommandExecutor(ITypeKey<CommandExecutor>.Instance)
            .WithDomainEventDispatcher(ITypeKey<DomainEventsDispatcher>.Instance);
    }

    // the outbox, the inbox and the internal commands of the module; their workers keep the default batch, idle
    // timeout, retry and parallelism of ModuleMessagingConfiguration unless the module sets them after this call
    protected void AddStandardMessaging<TContext>(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder) where TContext : DbContext
    {
        builder
            .WithDomainNotificationOpenGenericType(typeof(IDomainEventNotification<>))
            .WithInboxRepository(ITypeKey<InboxRepository<TContext>>.Instance)
            .WithInboxProcessor(ITypeKey<InboxMessageProcessor>.Instance)
            .WithOutboxRepository(ITypeKey<OutboxRepository<TContext>>.Instance)
            .WithOutboxProcessor(ITypeKey<OutboxMessageProcessor>.Instance)
            .WithInternalCommandScheduler(ITypeKey<InternalCommandScheduler>.Instance)
            .WithInternalCommandProcessor(ITypeKey<InternalCommandProcessor>.Instance);
    }
}
