using System.Collections.Concurrent;
using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.GroupMessages;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Groups.IntegrationTests;

// the groups module alone with its outbox, inbox and timeout loops and a scripted model, it keeps every event of a run it
// publishes; the graph builder is the one of authorization, but nothing builds it, so the relations are not checked here
public class GroupsModuleHost : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    private readonly IReadOnlyList<IHostedService> _workers;
    private readonly PublishedEvents _published = new();

    // no connection string keeps the module in memory; retries in milliseconds, so a test with a failing handler does not
    // wait seconds; a random key for the api keys of the accounts
    private static IConfiguration CreateConfiguration(GroupsCompositionRoot root) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Messaging:Retry:BaseDelay"] = "00:00:00.010",
            ["Messaging:Retry:MaxDelay"] = "00:00:00.200",
            [$"Modules:{root.GetModuleName()}:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        })
        .Build();

    public InMemoryEventBus EventBus { get; } = new();
    public GroupsCompositionRoot Root { get; }
    public ScriptedChatClientProvider Model { get; }
    public FakeClientConnections Connections { get; } = new();

    public IReadOnlyList<IIntegrationEvent> Published => _published.Snapshot();

    private GroupsModuleHost(ScriptedChatClientProvider model, TimeProvider? timeoutClock)
    {
        Model = model;
        var generatorOptions = new ExecutionPlanGeneratorOptions(TimeoutSeconds: 5);
        Root = timeoutClock is null
            ? new GroupsCompositionRoot(Connections, [model], generatorOptions)
            : new RootWithTimeoutClock(Connections, model, generatorOptions, timeoutClock);

        Root.Initialize(CreateConfiguration(Root), EventBus, AuthorizationCompositionRoot.GetBuilder());
        EventBus.Subscribe<AgentRunStartedIntegrationEvent>(_published);
        EventBus.Subscribe<ExecutionPlanCreatedIntegrationEvent>(_published);
        EventBus.Subscribe<ExecutionPlanGenerationFailedIntegrationEvent>(_published);
        EventBus.Subscribe<AgentRunStatusChangedIntegrationEvent>(_published);
        EventBus.Subscribe<PlanStepStatusChangedIntegrationEvent>(_published);
        EventBus.Subscribe<AgentRunEndedIntegrationEvent>(_published);
        EventBus.Subscribe<ToolCallAssignedIntegrationEvent>(_published);
        EventBus.Subscribe<GroupMessageSentIntegrationEvent>(_published);

        // the outbox, inbox, internal commands and timeout workers of the module, started and stopped by this host
        using (var scope = Root.CreateScope())
            _workers = scope.ServiceProvider.GetServices<IHostedService>().ToList();
    }

    public static Task<GroupsModuleHost> StartAsync(CancellationToken cancellationToken, params ScriptedRound[] rounds) =>
        StartAsync(cancellationToken, null, rounds);

    // the clock is only the one of the timeout worker, the queues of the module keep the real time
    public static async Task<GroupsModuleHost> StartAsync(CancellationToken cancellationToken, TimeProvider? timeoutClock, params ScriptedRound[] rounds)
    {
        var host = new GroupsModuleHost(new ScriptedChatClientProvider(rounds), timeoutClock);
        foreach (var worker in host._workers)
            await worker.StartAsync(cancellationToken);

        return host;
    }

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

    public async Task<TEvent> WaitForPublishedAsync<TEvent>(Func<TEvent, bool> match, string description) where TEvent : IIntegrationEvent
    {
        TEvent? found = default;
        await WaitUntilAsync(() =>
        {
            found = Published.OfType<TEvent>().FirstOrDefault(match);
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

    // the module names its settings after the assembly of its root, so they have another name here than in the module itself
    private class RootWithTimeoutClock(IClientConnections connections, ScriptedChatClientProvider model, ExecutionPlanGeneratorOptions generatorOptions,
        TimeProvider clock) : GroupsCompositionRoot(connections, [model], generatorOptions)
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            base.ConfigureServices(services);
            services.Replace(ServiceDescriptor.Singleton(sp => ActivatorUtilities.CreateInstance<ToolCallTimeoutWorker>(sp, clock)));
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

    // the outbox loop publishes on its own thread
    private class PublishedEvents :
        IIntegrationEventHandler<AgentRunStartedIntegrationEvent>,
        IIntegrationEventHandler<ExecutionPlanCreatedIntegrationEvent>,
        IIntegrationEventHandler<ExecutionPlanGenerationFailedIntegrationEvent>,
        IIntegrationEventHandler<AgentRunStatusChangedIntegrationEvent>,
        IIntegrationEventHandler<PlanStepStatusChangedIntegrationEvent>,
        IIntegrationEventHandler<AgentRunEndedIntegrationEvent>,
        IIntegrationEventHandler<ToolCallAssignedIntegrationEvent>,
        IIntegrationEventHandler<GroupMessageSentIntegrationEvent>
    {
        private readonly List<IIntegrationEvent> _events = new();
        private readonly Lock _lock = new();

        public Task HandleAsync(AgentRunStartedIntegrationEvent integrationEvent) => Add(integrationEvent);
        public Task HandleAsync(ExecutionPlanCreatedIntegrationEvent integrationEvent) => Add(integrationEvent);
        public Task HandleAsync(ExecutionPlanGenerationFailedIntegrationEvent integrationEvent) => Add(integrationEvent);
        public Task HandleAsync(AgentRunStatusChangedIntegrationEvent integrationEvent) => Add(integrationEvent);
        public Task HandleAsync(PlanStepStatusChangedIntegrationEvent integrationEvent) => Add(integrationEvent);
        public Task HandleAsync(AgentRunEndedIntegrationEvent integrationEvent) => Add(integrationEvent);
        public Task HandleAsync(ToolCallAssignedIntegrationEvent integrationEvent) => Add(integrationEvent);
        public Task HandleAsync(GroupMessageSentIntegrationEvent integrationEvent) => Add(integrationEvent);

        public IReadOnlyList<IIntegrationEvent> Snapshot()
        {
            lock (_lock)
                return _events.ToList();
        }

        private Task Add(IIntegrationEvent integrationEvent)
        {
            lock (_lock)
                _events.Add(integrationEvent);

            return Task.CompletedTask;
        }
    }
}
