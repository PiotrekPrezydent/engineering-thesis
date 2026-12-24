using System.Security.Cryptography;
using System.Text.Json;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.AgentRunTests.Providers;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.GroupMessages;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Groups.AgentRunTests.Hosting;

// the groups module in memory with the real model providers, its outbox, inbox and timeout loops and every integration event
// it publishes; no sql server and no http host, the clients of a scenario are always connected
public sealed class AgentRunHost : IAsyncDisposable
{
    // a real model needs seconds, a plan generation of the module stops after its own limit
    public static readonly TimeSpan RunTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);
    private static readonly ExecutionPlanGeneratorOptions GeneratorOptions = new(TimeoutSeconds: 60);

    private static readonly string[] EndStatuses = ["Completed", "Failed", "Cancelled", "Rejected", "PlanGenerationFailed"];

    private readonly IReadOnlyList<IHostedService> _workers;
    private readonly PublishedEvents _published = new();

    public InMemoryEventBus EventBus { get; } = new();
    public GroupsCompositionRoot Root { get; }

    private AgentRunHost()
    {
        Root = new GroupsCompositionRoot(new ConnectedClients(), chatClientProviders: null, GeneratorOptions);
        Root.Initialize(CreateConfiguration(), EventBus, AuthorizationCompositionRoot.GetBuilder());
        _published.SubscribeTo(EventBus);

        using var scope = Root.CreateScope();
        _workers = scope.ServiceProvider.GetServices<IHostedService>().ToList();
    }

    // no connection string keeps the module in memory; a random key protects the api keys of the accounts; the endpoints of
    // the slots may be private
    private static IConfiguration CreateConfiguration() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Messaging:Retry:BaseDelay"] = "00:00:00.050",
            ["Messaging:Retry:MaxDelay"] = "00:00:01",
            ["Modules:Groups:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        })
        .AddInMemoryCollection(Enumerable.Range(1, ProviderSlots.Count)
            .Select(ProviderSlots.Get)
            .Where(slot => slot.Endpoint is not null)
            .Select(slot => KeyValuePair.Create($"Modules:Groups:Outbound:AllowedPrivateHosts:{slot.Number}",
                (string?)$"{slot.Endpoint!.Host}:{slot.Endpoint.Port}")))
        .Build();

    public static async Task<AgentRunHost> StartAsync(CancellationToken cancellationToken)
    {
        var host = new AgentRunHost();
        foreach (var worker in host._workers)
            await worker.StartAsync(cancellationToken);

        return host;
    }

    public static bool HasEnded(AgentRunDto run) => EndStatuses.Contains(run.Status);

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

    // module state that the module api has no query for
    public async Task<TResult> ReadAsync<TResult>(Func<IReadModel, Task<TResult>> read)
    {
        await using var scope = Root.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<IReadModel>());
    }

    public async Task<AgentRunDto> GetRunAsync(Guid runId)
    {
        return await QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId))
               ?? throw new InvalidOperationException($"run {runId} does not exist");
    }

    // the run once it is in one of the statuses or has ended
    public async Task<AgentRunDto> WaitForRunAsync(Guid runId, params string[] statuses)
    {
        var run = await GetRunAsync(runId);
        await WaitUntilAsync(async () =>
        {
            run = await GetRunAsync(runId);
            return statuses.Contains(run.Status) || HasEnded(run);
        }, $"run in {string.Join(" or ", statuses)} or ended");

        return run;
    }

    // polls the condition until it holds, fails with the description after the timeout of a run
    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string description)
    {
        using var timeout = new CancellationTokenSource(RunTimeout);
        while (!await condition())
        {
            try
            {
                await Task.Delay(PollInterval, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"not met within {RunTimeout.TotalSeconds} s: {description}");
            }
        }
    }

    // every published event as json, for the check that no key leaves the module
    public string PublishedJson() => string.Join("\n", _published.Snapshot().Select(e => JsonSerializer.Serialize(e, e.GetType())));

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);

        await Root.DisposeAsync();
    }

    // the outbox loop publishes on its own thread
    private sealed class PublishedEvents :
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

        public void SubscribeTo(InMemoryEventBus eventBus)
        {
            eventBus.Subscribe<AgentRunStartedIntegrationEvent>(this);
            eventBus.Subscribe<ExecutionPlanCreatedIntegrationEvent>(this);
            eventBus.Subscribe<ExecutionPlanGenerationFailedIntegrationEvent>(this);
            eventBus.Subscribe<AgentRunStatusChangedIntegrationEvent>(this);
            eventBus.Subscribe<PlanStepStatusChangedIntegrationEvent>(this);
            eventBus.Subscribe<AgentRunEndedIntegrationEvent>(this);
            eventBus.Subscribe<ToolCallAssignedIntegrationEvent>(this);
            eventBus.Subscribe<GroupMessageSentIntegrationEvent>(this);
        }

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
