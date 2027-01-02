using Dara.Contracts.Hub;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR.Client;

namespace Dara.Clients.Web.Live;

// the signals of the hub for the pages, by the type of the notification; a signal carries no state, a page reads what it
// shows again over http. Every method is registered on the connection by its name in IAppHubClient
public sealed class PanelHubEvents(ILogger<PanelHubEvents> logger) : IAppHubClient
{
    private readonly Dictionary<Type, Delegate?> handlers = [];

    // gives back the action that ends the subscription
    public Action On<T>(Action<T> handler)
    {
        handlers[typeof(T)] = Delegate.Combine(handlers.GetValueOrDefault(typeof(T)), handler);
        return () => handlers[typeof(T)] = Delegate.Remove(handlers.GetValueOrDefault(typeof(T)), handler);
    }

    // every method of IAppHubClient on one new connection
    public void Register(HubConnection connection)
    {
        connection.On<ClientRegisteredNotification>(nameof(IAppHubClient.OnClientRegistered), OnClientRegistered);
        connection.On<ClientRenamedNotification>(nameof(IAppHubClient.OnClientRenamed), OnClientRenamed);
        connection.On<ClientRevokedNotification>(nameof(IAppHubClient.OnClientRevoked), OnClientRevoked);
        connection.On<ClientConnectionChangedNotification>(nameof(IAppHubClient.OnClientConnectionChanged), OnClientConnectionChanged);
        connection.On<GroupCreatedNotification>(nameof(IAppHubClient.OnGroupCreated), OnGroupCreated);
        connection.On<GroupMembersChangedNotification>(nameof(IAppHubClient.OnGroupMembersChanged), OnGroupMembersChanged);
        connection.On<GroupDeletedNotification>(nameof(IAppHubClient.OnGroupDeleted), OnGroupDeleted);
        connection.On<GroupMessageReceivedNotification>(nameof(IAppHubClient.OnGroupMessageReceived), OnGroupMessageReceived);
        connection.On<GroupDetailsChangedNotification>(nameof(IAppHubClient.OnGroupDetailsChanged), OnGroupDetailsChanged);
        connection.On<GroupAgentChangedNotification>(nameof(IAppHubClient.OnGroupAgentChanged), OnGroupAgentChanged);
        connection.On<ClientPluginsChangedNotification>(nameof(IAppHubClient.OnClientPluginsChanged), OnClientPluginsChanged);
        connection.On<StorageServerScanEndedNotification>(nameof(IAppHubClient.OnStorageServerScanEnded), OnStorageServerScanEnded);
        connection.On<AgentRunStartedNotification>(nameof(IAppHubClient.OnAgentRunStarted), OnAgentRunStarted);
        connection.On<ExecutionPlanCreatedNotification>(nameof(IAppHubClient.OnExecutionPlanCreated), OnExecutionPlanCreated);
        connection.On<ExecutionPlanGenerationFailedNotification>(nameof(IAppHubClient.OnExecutionPlanGenerationFailed),
            OnExecutionPlanGenerationFailed);
        connection.On<AgentRunStatusChangedNotification>(nameof(IAppHubClient.OnAgentRunStatusChanged), OnAgentRunStatusChanged);
        connection.On<ToolCallAssignedNotification>(nameof(IAppHubClient.OnToolCallAssigned), OnToolCallAssigned);
        connection.On<ToolCallWithdrawnNotification>(nameof(IAppHubClient.OnToolCallWithdrawn), OnToolCallWithdrawn);
        connection.On<PlanStepStatusChangedNotification>(nameof(IAppHubClient.OnPlanStepStatusChanged), OnPlanStepStatusChanged);
        connection.On<AgentRunEndedNotification>(nameof(IAppHubClient.OnAgentRunEnded), OnAgentRunEnded);
        connection.On<AccessChangedNotification>(nameof(IAppHubClient.OnAccessChanged), OnAccessChanged);
    }

    public Task OnClientRegistered(ClientRegisteredNotification notification) => Raise(notification);

    public Task OnClientRenamed(ClientRenamedNotification notification) => Raise(notification);

    public Task OnClientRevoked(ClientRevokedNotification notification) => Raise(notification);

    public Task OnClientConnectionChanged(ClientConnectionChangedNotification notification) => Raise(notification);

    public Task OnGroupCreated(GroupCreatedNotification notification) => Raise(notification);

    public Task OnGroupMembersChanged(GroupMembersChangedNotification notification) => Raise(notification);

    public Task OnGroupDeleted(GroupDeletedNotification notification) => Raise(notification);

    public Task OnGroupMessageReceived(GroupMessageReceivedNotification notification) => Raise(notification);

    public Task OnGroupDetailsChanged(GroupDetailsChangedNotification notification) => Raise(notification);

    public Task OnGroupAgentChanged(GroupAgentChangedNotification notification) => Raise(notification);

    public Task OnClientPluginsChanged(ClientPluginsChangedNotification notification) => Raise(notification);

    public Task OnStorageServerScanEnded(StorageServerScanEndedNotification notification) => Raise(notification);

    public Task OnAgentRunStarted(AgentRunStartedNotification notification) => Raise(notification);

    public Task OnExecutionPlanCreated(ExecutionPlanCreatedNotification notification) => Raise(notification);

    public Task OnExecutionPlanGenerationFailed(ExecutionPlanGenerationFailedNotification notification) =>
        Raise(notification);

    public Task OnAgentRunStatusChanged(AgentRunStatusChangedNotification notification) => Raise(notification);

    public Task OnToolCallAssigned(ToolCallAssignedNotification notification) => Raise(notification);

    public Task OnToolCallWithdrawn(ToolCallWithdrawnNotification notification) => Raise(notification);

    public Task OnPlanStepStatusChanged(PlanStepStatusChangedNotification notification) => Raise(notification);

    public Task OnAgentRunEnded(AgentRunEndedNotification notification) => Raise(notification);

    public Task OnAccessChanged(AccessChangedNotification notification) => Raise(notification);

    // a page that throws in its handler must not break the connection or the other pages
    private Task Raise<T>(T notification)
    {
        if (handlers.GetValueOrDefault(typeof(T)) is not { } subscribed)
            return Task.CompletedTask;

        foreach (var handler in subscribed.GetInvocationList().Cast<Action<T>>())
        {
            try
            {
                handler(notification);
            }
            catch (Exception e)
            {
                logger.LogWarning("A handler of {Signal} failed: {Message}", typeof(T).Name, e.Message);
            }
        }

        return Task.CompletedTask;
    }
}
