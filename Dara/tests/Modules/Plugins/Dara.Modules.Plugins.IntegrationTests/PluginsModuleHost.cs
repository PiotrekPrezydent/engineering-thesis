using System.Security.Cryptography;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Integration;
using Microsoft.EntityFrameworkCore;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Dara.Modules.Plugins.Integration.Installations;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Plugins.IntegrationTests;

// the plugins module alone with its outbox and inbox loops, it keeps every state it publishes
public class PluginsModuleHost : IAsyncDisposable
{
    // generous: every test runs its own host and loops in parallel, a wait ends as soon as its condition holds
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    private readonly IReadOnlyList<IHostedService> _workers;
    private readonly PublishedStates _published = new();

    public InMemoryEventBus EventBus { get; } = new();
    // no connection string keeps the module in memory; retries in milliseconds, so a test with a failing handler does
    // not wait seconds
    private static readonly Dictionary<string, string?> DefaultSettings = new()
    {
        ["Messaging:Retry:BaseDelay"] = "00:00:00.010",
        ["Messaging:Retry:MaxDelay"] = "00:00:00.200",
        ["Modules:Groups:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
    };

    public PluginsCompositionRoot Root { get; }

    // the files of the default server, a server of the test type "memory"
    public InMemoryFileStorageHandler Files { get; } = new();

    public FileStorageServer DefaultServer { get; } = FileStorageServer.CreateDefault(
        new FileStorageServerId(Guid.NewGuid()), new UserId(Guid.NewGuid()), "Test storage", InMemoryFileStorageHandler.TypeName, "http://memory.test/dara-plugins", null);

    public IReadOnlyList<InstalledPluginFunctionsChangedIntegrationEvent> Published => _published.Snapshot();

    public IReadOnlyList<ClientPluginsChangedIntegrationEvent> PublishedClientChanges => _published.ClientChanges();

    private PluginsModuleHost(IReadOnlyDictionary<string, string?>? settings, bool supportedStorage)
    {
        Root = new() { StorageHandlers = supportedStorage ? null : [Files] };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(DefaultSettings)
            .AddInMemoryCollection(settings ?? new Dictionary<string, string?>())
            .Build();
        Root.Initialize(configuration, EventBus, AuthorizationCompositionRoot.GetBuilder());
        EventBus.Subscribe<InstalledPluginFunctionsChangedIntegrationEvent>(_published);
        EventBus.Subscribe<ClientPluginsChangedIntegrationEvent>(_published);

        // the outbox, inbox and internal commands workers of the module, started and stopped by this host
        using (var scope = Root.CreateScope())
            _workers = scope.ServiceProvider.GetServices<IHostedService>().ToList();
    }

    // supported storage: the handlers of a real host, which send requests, instead of the one in memory. Prepare runs before
    // the workers
    public static async Task<PluginsModuleHost> StartAsync(CancellationToken cancellationToken, IReadOnlyDictionary<string, string?>? settings = null,
        bool supportedStorage = false, Func<PluginsModuleHost, Task>? prepare = null)
    {
        var host = new PluginsModuleHost(settings, supportedStorage);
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

    // waits until the outbox and the internal commands are processed (checked twice, a handler may enqueue a cascade),
    // so no cascade races the next command of a test on an installation
    public async Task WaitForCascadesAsync()
    {
        using var timeoutCts = new CancellationTokenSource(Timeout);
        var settledChecks = 0;

        while (settledChecks < 2)
        {
            var pending = await ReadAsync(async read =>
            {
                var outbox = await read.Query<OutboxMessage>().Where(m => m.ProcessedDate == null).Select(m => m.Type + " " + m.LastError).ToListAsync();
                var commands = await read.Query<InternalCommand>().Where(c => c.ProcessedDate == null).Select(c => c.Type + " " + c.LastError).ToListAsync();
                return outbox.Concat(commands).ToList();
            });
            settledChecks = pending.Count == 0 ? settledChecks + 1 : 0;

            try
            {
                await Task.Delay(PollInterval, timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"cascades not processed within {Timeout.TotalSeconds} s: {string.Join(" | ", pending)}");
            }
        }
    }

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

    public async Task<InstalledPluginFunctionsChangedIntegrationEvent> WaitForPublishedAsync(Func<InstalledPluginFunctionsChangedIntegrationEvent, bool> match, string description)
    {
        InstalledPluginFunctionsChangedIntegrationEvent? found = null;
        await WaitUntilAsync(() =>
        {
            found = Published.FirstOrDefault(match);
            return Task.FromResult(found is not null);
        }, description);

        return found!;
    }

    // polls the condition until it holds, fails with the description when the timeout passes
    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string description)
    {
        using var timeoutCts = new CancellationTokenSource(Timeout);

        while (!await condition())
        {
            try
            {
                await Task.Delay(PollInterval, timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"not met within {Timeout.TotalSeconds} s: {description}");
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);

        await Root.DisposeAsync();
    }

    // the outbox loop publishes on its own thread
    private class PublishedStates :
        IIntegrationEventHandler<InstalledPluginFunctionsChangedIntegrationEvent>,
        IIntegrationEventHandler<ClientPluginsChangedIntegrationEvent>
    {
        private readonly List<InstalledPluginFunctionsChangedIntegrationEvent> _events = new();
        private readonly List<ClientPluginsChangedIntegrationEvent> _clientChanges = new();
        private readonly Lock _lock = new();

        public Task HandleAsync(InstalledPluginFunctionsChangedIntegrationEvent integrationEvent)
        {
            lock (_lock)
                _events.Add(integrationEvent);

            return Task.CompletedTask;
        }

        public Task HandleAsync(ClientPluginsChangedIntegrationEvent integrationEvent)
        {
            lock (_lock)
                _clientChanges.Add(integrationEvent);

            return Task.CompletedTask;
        }

        public IReadOnlyList<ClientPluginsChangedIntegrationEvent> ClientChanges()
        {
            lock (_lock)
                return _clientChanges.ToList();
        }

        public IReadOnlyList<InstalledPluginFunctionsChangedIntegrationEvent> Snapshot()
        {
            lock (_lock)
                return _events.ToList();
        }
    }
}
