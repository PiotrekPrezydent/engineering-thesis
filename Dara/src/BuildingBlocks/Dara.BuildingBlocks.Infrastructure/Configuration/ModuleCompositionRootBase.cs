using System.Reflection;
using System.Text.Json;
using Dara.BuildingBlocks.Application;
using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Logging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Configuration;

// the services of one module in a container of its own; the host adds the module to its services with
// AddModule<TModule> of the api (the module interface per host scope and the hosted services of the module) and
// disposes the root at shutdown
// TModule: the interface the host calls, its assembly is the Application of the module
public abstract class ModuleCompositionRootBase<TModule, TImplementation, TContext> : IModuleCompositionRoot, IDisposable
    where TModule : class, IModule
    where TImplementation : ModuleBase, TModule
    where TContext : DbContext, IReadModel
{
    private static readonly Assembly Application = typeof(TModule).Assembly;
    private static readonly Assembly Infrastructure = typeof(TImplementation).Assembly;

    private ServiceProvider? _services;

    // the configuration the host gives to Initialize; set before any Configure method runs
    protected IConfiguration Configuration { get; private set; } = null!;

    public abstract string ModuleName { get; }

    // null: SQL Server with the address of the configuration; tests give a database in memory
    public Action<DbContextOptionsBuilder>? Database { get; init; }

    // Modules:<Module> of the configuration, the settings of this module only (its options, Messaging)
    protected IConfiguration ModuleSection => Configuration.GetSection($"Modules:{ModuleName}");

    // what the module has when the configuration says nothing
    protected virtual ModuleMessagingOptions DefaultMessaging => new();

    // the json of the messages in the queues of the module; one with polymorphic value objects adds their subtypes
    protected virtual JsonSerializerOptions MessageJson => JsonSerializerOptions.Default;

    private ServiceProvider Services => _services ?? throw new InvalidOperationException($"{GetType().FullName} is not initialized.");

    public IServiceScope CreateScope() => Services.CreateScope();

    public AsyncServiceScope CreateAsyncScope() => Services.CreateAsyncScope();

    // disposes the container of the module with its workers and singletons; the container holds the root as an
    // instance, so it does not dispose the root back
    public async ValueTask DisposeAsync()
    {
        if (_services != null)
            await _services.DisposeAsync();
    }

    public void Dispose()
    {
        _services?.Dispose();
    }

    public void Initialize(IConfiguration configuration, IEventBus eventBus, IRelationGraphBuilder graphBuilder)
    {
        Configuration = configuration;
        ConfigureRelations(graphBuilder);

        IServiceCollection services = new ServiceCollection();
        services.AddSingleton<IModuleCompositionRoot>(this);
        services.AddSingleton(eventBus);
        services.AddScoped<TModule, TImplementation>();
        services.AddScoped<ICommandExecutor, CommandExecutor>();
        services.AddModuleDataAccess<TContext>(Infrastructure, Database ?? SqlServer(configuration));
        services.AddModuleHandlers(Application);
        services.AddModuleMessaging<TContext>(Application, ReadMessagingOptions(), MessageJson);
        services.AddLogging(ConfigureLogging);
        // last, so a module can replace a service from above
        ConfigureServices(services);

        _services = services.BuildServiceProvider();
        eventBus.SubscribeInbox(Application, this);
    }

    // the resources of the module with their relations and permissions; runs before ConfigureServices
    protected abstract void ConfigureRelations(IRelationGraphBuilder graphBuilder);

    // services that only this module has
    protected abstract void ConfigureServices(IServiceCollection services);

    private Action<DbContextOptionsBuilder> SqlServer(IConfiguration configuration)
    {
        var connectionString = ModuleConnectionStrings.Of(configuration, ModuleName);
        return options => options.UseModuleDatabase(connectionString);
    }

    // Messaging of the configuration (shared by every module), then Modules:<Module>:Messaging (only what differs)
    private ModuleMessagingOptions ReadMessagingOptions()
    {
        return DefaultMessaging
            .OverriddenBy(Configuration.GetSection("Messaging"))
            .OverriddenBy(ModuleSection.GetSection("Messaging"));
    }

    private void ConfigureLogging(ILoggingBuilder logging)
    {
        logging.ClearProviders();
        logging.AddConfiguration(Configuration.GetSection("Logging"));
        logging.AddProvider(new ModuleLoggerProvider(ModuleName));
        // on SQL Server ef logs every command at Information; its warnings and errors stay
        logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
    }
}
