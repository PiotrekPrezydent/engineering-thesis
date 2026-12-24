using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Authorization.Integration.RelationTuples;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Authorization.IntegrationTests;

// the authorization module with its loops and the relation graph of the real modules, put together like in the api. The
// other modules only define their resources here, their loops do not run: a test publishes the changes of the relations
// that they would publish
public sealed class AuthorizationModuleHost : IAsyncDisposable
{
    private readonly GroupsCompositionRoot _groups = new(new NoConnections());
    private readonly IdentityCompositionRoot _identity = new();
    private readonly PluginsCompositionRoot _plugins = new();
    private readonly AuthorizationCompositionRoot _root = new();
    private readonly InMemoryEventBus _eventBus = new();
    private readonly IReadOnlyList<IHostedService> _workers;

    public PublishedEvents Published { get; } = new();

    private AuthorizationModuleHost()
    {
        var configuration = CreateConfiguration();
        var graphBuilder = AuthorizationCompositionRoot.GetBuilder();

        _identity.Initialize(configuration, _eventBus, graphBuilder);
        _groups.Initialize(configuration, _eventBus, graphBuilder);
        _plugins.Initialize(configuration, _eventBus, graphBuilder);
        // the last one, it builds the graph
        _root.Initialize(configuration, _eventBus, graphBuilder);
        Published.Record<RelationsChangedIntegrationEvent>(_eventBus);

        using var scope = _root.CreateScope();
        _workers = scope.ServiceProvider.GetServices<IHostedService>().ToList();
    }

    // no connection string keeps the modules in memory
    private IConfiguration CreateConfiguration() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Messaging:Retry:BaseDelay"] = "00:00:00.010",
            ["Messaging:Retry:MaxDelay"] = "00:00:00.200",
            [$"Modules:{_groups.GetModuleName()}:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        })
        .Build();

    public static async Task<AuthorizationModuleHost> StartAsync()
    {
        var host = new AuthorizationModuleHost();
        foreach (var worker in host._workers)
            await worker.StartAsync(TestContext.Current.CancellationToken);

        return host;
    }

    // every call has its own scope, like a call of the api
    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await using var scope = _root.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAuthorizationModule>().ExecuteCommandAsync(command);
    }

    public async Task<TResult> QueryAsync<TQuery, TResult>(TQuery query) where TQuery : IQuery<TResult>
    {
        await using var scope = _root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAuthorizationModule>().ExecuteQueryAsync<TQuery, TResult>(query);
    }

    // publishes the event like another module and returns after the module has read it, with the number of given up messages
    public async Task<int> PublishAsync(RelationTuplesChangedIntegrationEvent integrationEvent)
    {
        await _eventBus.PublishAsync(integrationEvent);
        return await WaitForEmptyQueuesAsync();
    }

    // after it nothing more happens in the background, so a test can also say what did not happen
    public async Task<int> WaitForEmptyQueuesAsync()
    {
        ModuleQueuesState? state = null;
        await Eventually.WaitUntilAsync(async () =>
        {
            state = await _root.ReadQueuesAsync(TestContext.Current.CancellationToken);
            return state.IsEmpty;
        }, "empty queues of the module");

        return state!.Parked;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);

        await _root.DisposeAsync();
        await _plugins.DisposeAsync();
        await _groups.DisposeAsync();
        await _identity.DisposeAsync();
    }

    private sealed class NoConnections : IClientConnections
    {
        public bool IsConnected(Guid clientId) => false;
    }
}
