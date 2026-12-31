using System.Collections.Concurrent;
using System.Globalization;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Workers;
using Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.GroupMessages;
using Dara.Modules.Groups.Integration.Groups;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Groups.IntegrationTests;

// the groups module alone with its outbox, inbox and timeout loops and a scripted model, it keeps every event it publishes;
// the graph builder is the one of authorization, but nothing builds it, so no permission is checked here
public class GroupsModuleHost : IAsyncDisposable
{
    private readonly IReadOnlyList<IHostedService> _workers;

    // retries in milliseconds, so a test with a failing handler does not wait seconds; a random key for the api keys of the
    // accounts
    private static IConfiguration CreateConfiguration(GroupsHostSettings host)
    {
        var keys = host.Keys ?? new ServerKeys(ServerKeys.NewKey(), 1);
        var settings = new Dictionary<string, string?>
        {
            ["Messaging:Retry:BaseDelay"] = "00:00:00.010",
            ["Messaging:Retry:MaxDelay"] = "00:00:00.200",
            ["Modules:Groups:ApiKeyProtection:Key"] = keys.Current,
            ["Modules:Groups:ApiKeyProtection:KeyVersion"] = keys.Version.ToString(CultureInfo.InvariantCulture)
        };
        if (keys.Previous is not null)
            settings[$"Modules:Groups:ApiKeyProtection:PreviousKeys:{keys.Version - 1}"] = keys.Previous;
        if (host.AllowedPrivateHost is not null)
            settings["Modules:Groups:Outbound:AllowedPrivateHosts:0"] = host.AllowedPrivateHost;

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

    public InMemoryEventBus EventBus { get; } = new();
    public GroupsCompositionRoot Root { get; }
    public ScriptedChatClientProvider Model { get; }
    public FakeClientConnections Connections { get; } = new();
    public PublishedEvents Published { get; } = new();

    private GroupsModuleHost(ScriptedChatClientProvider model, GroupsHostSettings settings)
    {
        Model = model;
        var generatorOptions = new ExecutionPlanGeneratorOptions(settings.ModelTimeoutSeconds);
        IReadOnlyList<IChatClientProvider>? providers = settings.RealProviders ? null : [model];
        var database = settings.Database ?? InMemoryDatabase.Create();
        Root = settings.TimeoutClock is null && settings.PlanClock is null && settings.ModuleClock is null
            ? new GroupsCompositionRoot(Connections, providers, generatorOptions) { Database = database }
            : new RootWithClocks(Connections, providers, generatorOptions, settings) { Database = database };

        Root.Initialize(CreateConfiguration(settings), EventBus, AuthorizationCompositionRoot.GetBuilder());
        Published
            .Record<GroupCreatedIntegrationEvent>(EventBus)
            .Record<GroupDeletedIntegrationEvent>(EventBus)
            .Record<GroupDetailsChangedIntegrationEvent>(EventBus)
            .Record<GroupAgentChangedIntegrationEvent>(EventBus)
            .Record<MemberJoinedGroupIntegrationEvent>(EventBus)
            .Record<MemberLeftGroupIntegrationEvent>(EventBus)
            .Record<MemberRemovedFromGroupIntegrationEvent>(EventBus)
            .Record<GroupMessageSentIntegrationEvent>(EventBus)
            .Record<AgentRunStartedIntegrationEvent>(EventBus)
            .Record<ExecutionPlanCreatedIntegrationEvent>(EventBus)
            .Record<ExecutionPlanGenerationFailedIntegrationEvent>(EventBus)
            .Record<AgentRunStatusChangedIntegrationEvent>(EventBus)
            .Record<PlanStepStatusChangedIntegrationEvent>(EventBus)
            .Record<AgentRunEndedIntegrationEvent>(EventBus)
            .Record<ToolCallAssignedIntegrationEvent>(EventBus)
            .Record<ToolCallWithdrawnIntegrationEvent>(EventBus)
            .Record<RelationTuplesChangedIntegrationEvent>(EventBus);

        // the outbox, inbox, internal commands and timeout workers of the module, started and stopped by this host
        using (var scope = Root.CreateScope())
            _workers = settings.ModuleClock is null ? scope.ServiceProvider.GetServices<IHostedService>().ToList() : [];
    }

    public static Task<GroupsModuleHost> StartAsync(CancellationToken cancellationToken, params ScriptedRound[] rounds) =>
        StartAsync(cancellationToken, new GroupsHostSettings(), rounds);

    public static async Task<GroupsModuleHost> StartAsync(CancellationToken cancellationToken, GroupsHostSettings settings, params ScriptedRound[] rounds)
    {
        var host = new GroupsModuleHost(new ScriptedChatClientProvider(rounds), settings);
        await host.StartWorkersAsync();
        return host;
    }

    public async Task StartWorkersAsync()
    {
        foreach (var worker in _workers)
            await worker.StartAsync(TestContext.Current.CancellationToken);
    }

    // from now on commands still work, but nothing happens after them
    public async Task StopWorkersAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);
    }

    // without loops nothing leaves the queues
    public Task WaitForEmptyQueuesAsync() =>
        _workers.Count == 0 ? Task.CompletedTask : Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

    // every call has its own scope, like a call of the hub
    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await using var scope = Root.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IGroupsModule>().ExecuteCommandAsync(command);
    }

    public async Task<TResult> ExecuteAsync<TCommand, TResult>(TCommand command) where TCommand : ICommand<TResult>
    {
        await using var scope = Root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IGroupsModule>().ExecuteCommandAsync<TCommand, TResult>(command);
    }

    public async Task<TResult> QueryAsync<TQuery, TResult>(TQuery query) where TQuery : IQuery<TResult>
    {
        await using var scope = Root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IGroupsModule>().ExecuteQueryAsync<TQuery, TResult>(query);
    }

    // reads module state that the module api has no query for
    public async Task<TResult> ReadAsync<TResult>(Func<IReadModel, Task<TResult>> read)
    {
        await using var scope = Root.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<IReadModel>());
    }

    public async ValueTask DisposeAsync()
    {
        await StopWorkersAsync();
        await Root.DisposeAsync();
    }

    private class RootWithClocks(IClientConnections connections, IReadOnlyList<IChatClientProvider>? providers,
        ExecutionPlanGeneratorOptions generatorOptions, GroupsHostSettings settings) : GroupsCompositionRoot(connections, providers, generatorOptions)
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            base.ConfigureServices(services);
            if (settings.ModuleClock is { } moduleClock)
                services.Replace(ServiceDescriptor.Singleton(moduleClock));
            if (settings.TimeoutClock is { } timeoutClock)
                services.Replace(ServiceDescriptor.Singleton(sp => ActivatorUtilities.CreateInstance<ToolCallTimeoutWorker>(sp, timeoutClock)));
            if (settings.PlanClock is { } planClock)
                services.Replace(ServiceDescriptor.Singleton(sp => ActivatorUtilities.CreateInstance<PlanGenerationTimeoutWorker>(sp, planClock)));
        }
    }

    // the hub of the host in the tests: a test says which clients are connected
    public class FakeClientConnections : IClientConnections
    {
        private readonly ConcurrentDictionary<Guid, bool> _connected = new();

        public void Connect(params Guid[] clientIds)
        {
            foreach (var clientId in clientIds)
                _connected[clientId] = true;
        }

        public void Disconnect(Guid clientId) => _connected.TryRemove(clientId, out _);

        public bool IsConnected(Guid clientId) => _connected.ContainsKey(clientId);
    }
}
