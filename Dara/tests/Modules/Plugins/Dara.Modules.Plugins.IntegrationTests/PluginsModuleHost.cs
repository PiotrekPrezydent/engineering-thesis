using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Dara.Modules.Plugins.Integration.Installations;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Dara.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Plugins.IntegrationTests;

// the plugins module alone with its outbox and inbox loops
public class PluginsModuleHost : IAsyncDisposable
{
    private readonly IReadOnlyList<IHostedService> _workers;

    // no connection string keeps the module in memory; retries in milliseconds, so a test with a failing handler does
    // not wait seconds
    private static readonly Dictionary<string, string?> DefaultSettings = new()
    {
        ["Messaging:Retry:BaseDelay"] = "00:00:00.010",
        ["Messaging:Retry:MaxDelay"] = "00:00:00.200",
        ["Modules:Groups:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
    };

    public InMemoryEventBus EventBus { get; } = new();

    public PluginsCompositionRoot Root { get; }

    // the files of the default server, a server of the test type "memory"
    public InMemoryFileStorageHandler Files { get; } = new();

    public FileStorageServer DefaultServer { get; } = FileStorageServer.CreateDefault(
        new FileStorageServerId(Guid.NewGuid()), new UserId(Guid.NewGuid()), "Test storage", InMemoryFileStorageHandler.TypeName, "http://memory.test/dara-plugins", null);

    // every state of an installation and every notice to a client
    public PublishedEvents Published { get; } = new();

    private PluginsModuleHost(IReadOnlyDictionary<string, string?>? settings, bool supportedStorage, TimeProvider? clock)
    {
        Root = clock is null ? new PluginsCompositionRoot { StorageHandlers = supportedStorage ? null : [Files] } : new RootWithClock(clock) { StorageHandlers = [Files] };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(DefaultSettings)
            .AddInMemoryCollection(settings ?? new Dictionary<string, string?>())
            .Build();
        Root.Initialize(configuration, EventBus, AuthorizationCompositionRoot.GetBuilder());
        Published
            .Record<InstalledPluginFunctionsChangedIntegrationEvent>(EventBus)
            .Record<ClientPluginsChangedIntegrationEvent>(EventBus);

        // the outbox, inbox and internal commands workers of the module, started and stopped by this host
        using (var scope = Root.CreateScope())
            _workers = clock is null ? scope.ServiceProvider.GetServices<IHostedService>().ToList() : [];
    }

    // supported storage: the handlers of a real host, which send requests, instead of the one in memory. Prepare runs before
    // the workers. With a clock the whole module takes it and runs no loops: the order of queued commands is shared by the process and
    // needs a clock that runs
    public static async Task<PluginsModuleHost> StartAsync(CancellationToken cancellationToken, IReadOnlyDictionary<string, string?>? settings = null,
        bool supportedStorage = false, Func<PluginsModuleHost, Task>? prepare = null, TimeProvider? clock = null)
    {
        var host = new PluginsModuleHost(settings, supportedStorage, clock);
        await host.AddServerAsync(host.DefaultServer);
        if (prepare is not null)
            await prepare(host);

        foreach (var worker in host._workers)
            await worker.StartAsync(cancellationToken);

        return host;
    }

    // every call has its own scope, like a call of the hub
    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await using var scope = Root.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteCommandAsync(command);
    }

    public async Task<TResult> ExecuteAsync<TCommand, TResult>(TCommand command) where TCommand : ICommand<TResult>
    {
        await using var scope = Root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteCommandAsync<TCommand, TResult>(command);
    }

    public async Task<TResult> QueryAsync<TQuery, TResult>(TQuery query) where TQuery : IQuery<TResult>
    {
        await using var scope = Root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteQueryAsync<TQuery, TResult>(query);
    }

    // reads module state that the module api has no query for
    public async Task<TResult> ReadAsync<TResult>(Func<IReadModel, Task<TResult>> read)
    {
        await using var scope = Root.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<IReadModel>());
    }

    // no work queued by one command runs into the next command of the test
    public Task WaitForEmptyQueuesAsync() => EmptyQueues.WaitUntilProcessedAsync([Root], TestContext.Current.CancellationToken);

    // a file storage server in the database of the module, as Dara.MigrationService adds the default one
    public async Task AddServerAsync(FileStorageServer server)
    {
        await using var scope = Root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsContext>();
        context.FileStorageServers.Add(server);
        await context.SaveChangesAsync();
    }

    // the file of a release on the default server, null when it was never uploaded
    public Stream? OpenFile(string hash)
    {
        return Files.Find(hash) is { } bytes ? new MemoryStream(bytes) : null;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);

        await Root.DisposeAsync();
    }

    // the module names its settings after the assembly of its root, so they have another name here than in the module itself
    private class RootWithClock(TimeProvider clock) : PluginsCompositionRoot
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            base.ConfigureServices(services);
            services.Replace(ServiceDescriptor.Singleton(clock));
        }
    }
}
