using Dara.Server.BuildingBlocks.Infrastructure.Messaging;
using Dara.Server.BuildingBlocks.Infrastructure.Configuration;
using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Server.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Server.BuildingBlocks.Infrastructure.Processing.InternalCommands;
using Microsoft.EntityFrameworkCore;
using Dara.Server.Modules.Plugins.Application;
using Dara.Server.Modules.Plugins.Application.Files;
using Dara.Server.Modules.Plugins.Infrastructure;
using Dara.Server.Modules.Plugins.Infrastructure.Files;
using Dara.Server.Modules.Plugins.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Server.Modules.Plugins.IntegrationTests;

// the plugins module alone with its outbox and inbox loops, it keeps every state it publishes
public class PluginsModuleHost : IAsyncDisposable
{
    // generous: every test runs its own host and loops in parallel, a wait ends as soon as its condition holds
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    private readonly ServiceProvider _services;
    private readonly IReadOnlyList<IHostedService> _workers;
    private readonly PublishedStates _published = new();
    private readonly string _filesFolder = Path.Combine(Path.GetTempPath(), "plugins-tests-" + Guid.NewGuid().ToString("N"));

    public InMemoryEventBus EventBus { get; } = new();
    // retries in milliseconds, so a test with a failing handler does not wait seconds
    public static readonly MessageProcessingOptions ProcessingOptions = new()
    {
        Retry = new RetryPolicy(TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(200)),
    };

    public PluginsCompositionRoot Root { get; }

    public IReadOnlyList<InstalledPluginFunctionsChangedIntegrationEvent> Published => _published.Snapshot();

    public IReadOnlyList<ClientPluginsChangedIntegrationEvent> PublishedClientChanges => _published.ClientChanges();

    private PluginsModuleHost()
    {
        Root = new() { ProcessingOptions = ProcessingOptions, FilesOptions = new PluginFilesOptions { Folder = _filesFolder } };
        var services = new ServiceCollection();
        Root.Initialize(services, EventBus);
        EventBus.Subscribe<InstalledPluginFunctionsChangedIntegrationEvent>(_published);
        EventBus.Subscribe<ClientPluginsChangedIntegrationEvent>(_published);

        _services = services.BuildServiceProvider();
        _workers = _services.GetServices<IHostedService>().ToList();
    }

    public static async Task<PluginsModuleHost> StartAsync(CancellationToken cancellationToken)
    {
        var host = new PluginsModuleHost();
        foreach (var worker in host._workers)
            await worker.StartAsync(cancellationToken);

        return host;
    }

    // every call has its own scope, like a call of the hub
    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteCommandAsync(command);
    }

    public async Task<TResult> ExecuteAsync<TCommand, TResult>(TCommand command) where TCommand : ICommand<TResult>
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteCommandAsync<TCommand, TResult>(command);
    }

    public async Task<TResult> QueryAsync<TQuery, TResult>(TQuery query) where TQuery : IQuery<TResult>
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteQueryAsync<TQuery, TResult>(query);
    }

    // reads module state that the module api has no query for
    public async Task<TResult> ReadAsync<TResult>(Func<IReadModel, Task<TResult>> read)
    {
        await using var scope = Root.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<IReadModel>());
    }

    // waits until the outbox and the internal commands are processed (checked twice, a handler may enqueue a cascade),
    // so no cascade races the next command of a test on the version of an installation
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

    // the file of a release from the store of the module, null when it was never saved
    public async Task<Stream?> OpenFileAsync(string hash)
    {
        await using var scope = Root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPluginFileStore>().OpenAsync(hash);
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

        await _services.DisposeAsync();

        if (Directory.Exists(_filesFolder))
            Directory.Delete(_filesFolder, recursive: true);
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
