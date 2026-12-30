using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.UnitTests.DataAccess;
using Dara.BuildingBlocks.UnitTests.Handlers;
using Dara.BuildingBlocks.UnitTests.Messages;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.BuildingBlocks.UnitTests;

// a module of BuildingBlocks only: its own DbContext (ModuleContextBase loads the Domain assembly of a module by name),
// the internal commands, outbox and inbox services and test handlers driven by the Probe
public sealed class TestModule : IModuleCompositionRoot, IAsyncDisposable
{
    // a new instance each time, so a test can change it; a worker that misses a signal or the time of a retry sleeps longer
    // than a test waits
    public static ModuleMessagingConfiguration FastOptions => ModuleMessagingConfiguration.GetBuilder()
        .WithIdleTimeout(TimeSpan.FromMinutes(5))
        .WithRetry(new RetryPolicy(TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(100)))
        .Build();

    public string ModuleName => "Test";

    private readonly ServiceProvider _provider;
    private readonly List<IHostedService> _started = [];

    public Probe Probe { get; }

    public TestModule(ModuleMessagingConfiguration? options = null, Action<IServiceCollection>? configure = null, TimeProvider? clock = null)
    {
        var services = new ServiceCollection();
        var database = InMemoryDatabase.Create();

        services.AddDbContext<TestDbContext>((sp, options) =>
        {
            database(options);
            options.AddInterceptors(new FailingRecordsInterceptor(sp.GetRequiredService<Probe>()));
        });
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TestDbContext>());
        services.AddLogging();
        services.AddSingleton(options ?? FastOptions);
        services.AddSingleton(clock ?? TimeProvider.System);
        services.AddSingleton<IModuleCompositionRoot>(this);
        services.AddSingleton<Probe>();

        services.AddScoped<IHandlersResolver, HandlersResolver>();
        services.AddSingleton<IDomainEventNotificationMapper>(new DomainEventNotificationMapper(
            new Dictionary<Type, Type> { [typeof(TestDomainEvent)] = typeof(TestNotification) }));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ICommandExecutor, CommandExecutor>();

        services.AddScoped<IInternalCommandScheduler, InternalCommandScheduler>();
        services.AddScoped<CommandCancellation>();
        services.AddScoped<IInternalCommandProcessor, InternalCommandProcessor>();
        services.AddScoped<IInternalCommandRepository, InternalCommandRepository>();
        services.AddSingleton<IInternalCommandsTypeMapper>(InternalCommandsTypeMapper.FromAssembly(typeof(TestModule).Assembly));
        services.AddSingleton(typeof(QueueSignal<>));
        services.AddSingleton<InternalCommandsBackgroundWorker>();

        var outboxMap = new BiDictionary<Type, string>();
        outboxMap.Add(typeof(TestNotification), nameof(TestNotification));
        services.AddSingleton<IOutboxMessagesTypeMapper>(new OutboxMessagesTypeMapper(outboxMap));
        services.AddScoped<IEventMessageRepository<OutboxMessage>, OutboxRepository<TestDbContext>>();
        services.AddScoped<OutboxMessageContext>();
        services.AddTransient<IEventMessageProcessor<OutboxMessage>, OutboxMessageProcessor>();
        services.AddSingleton<EventMessageWorker<OutboxMessage>>();

        var inboxMap = new BiDictionary<Type, string>();
        inboxMap.Add(typeof(TestIntegrationEvent), nameof(TestIntegrationEvent));
        services.AddSingleton<IInboxMessagesTypeMapper>(new InboxMessagesTypeMapper(inboxMap));
        services.AddScoped<IInboxRepository, InboxRepository<TestDbContext>>();
        services.AddScoped<IEventMessageRepository<InboxMessage>>(sp => sp.GetRequiredService<IInboxRepository>());
        services.AddTransient<IEventMessageProcessor<InboxMessage>, InboxMessageProcessor>();
        services.AddSingleton<EventMessageWorker<InboxMessage>>();

        services.AddScoped<ICommandHandler<EffectCommand>, EffectCommandHandler>();
        services.AddScoped<ICommandHandler<OrderedEffectCommand>, EffectCommandHandler>();
        services.AddScoped<ICommandHandler<GroupedEffectCommand>, EffectCommandHandler>();
        services.AddScoped<ICommandHandler<NoEffectCommand>, NoEffectCommandHandler>();

        configure?.Invoke(services);

        _provider = services.BuildServiceProvider();
        Probe = _provider.GetRequiredService<Probe>();
    }

    public IServiceScope CreateScope() => _provider.CreateScope();

    public AsyncServiceScope CreateAsyncScope() => _provider.CreateAsyncScope();

    public void Initialize(IConfiguration configuration, IEventBus eventBus, IRelationGraphBuilder graphBuilder) => throw new NotSupportedException();

    public T GetRequiredService<T>() where T : notnull => _provider.GetRequiredService<T>();

    public async Task StartAsync<TWorker>() where TWorker : IHostedService
    {
        var worker = _provider.GetRequiredService<TWorker>();
        await worker.StartAsync(CancellationToken.None);
        _started.Add(worker);
    }

    // queues the commands in one scope and saves them with one SaveChanges, as a handler of a message does
    public async Task EnqueueAsync(params ICommand[] commands)
    {
        await using var scope = CreateAsyncScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<IInternalCommandScheduler>();
        foreach (var command in commands)
            await scheduler.EnqueueAsync(command);

        await scope.ServiceProvider.GetRequiredService<TestDbContext>().SaveChangesAsync();
    }

    public Task SaveAsync(params object[] rows) => ReadAsync(db =>
    {
        db.AddRange(rows);
        return db.SaveChangesAsync();
    });

    public async Task<T> ReadAsync<T>(Func<TestDbContext, Task<T>> query)
    {
        await using var scope = CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TestDbContext>());
    }

    public Task<int> CountEffectsAsync(string name) => ReadAsync(db => db.Effects.CountAsync(e => e.Name == name));

    public Task<InternalCommand> GetCommandAsync(string name) =>
        ReadAsync(db => db.InternalCommands.AsNoTracking().SingleAsync(c => c.Data.Contains($"\"Name\":\"{name}\"")));

    public Task WaitUntilProcessedAsync(string commandName) =>
        Eventually.WaitUntilAsync(async () => (await GetCommandAsync(commandName)).ProcessedDate != null, $"command {commandName} processed");

    public async ValueTask DisposeAsync()
    {
        Probe.ReleaseAll();
        foreach (var worker in _started)
            await worker.StopAsync(CancellationToken.None);

        await _provider.DisposeAsync();
    }
}
