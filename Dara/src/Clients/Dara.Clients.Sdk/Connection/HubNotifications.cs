using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Contracts.Hub;
using Dara.Contracts.Notifications;

namespace Dara.Clients.Sdk.Connection;

// every notification of the hub as an event of the client; a change of the plugins of this client also starts a
// synchronization of the plugins, a tool call assigned to it a reading of its waiting calls
internal sealed class HubNotifications : IAppHubClient
{
    private readonly Action<DaraClientEvent> _raise;
    private readonly Action _pluginsChanged;
    private readonly Action _toolCallAssigned;

    public HubNotifications(Action<DaraClientEvent> raise, Action pluginsChanged, Action toolCallAssigned)
    {
        _raise = raise;
        _pluginsChanged = pluginsChanged;
        _toolCallAssigned = toolCallAssigned;
    }

    public Task OnClientPluginsChanged(ClientPluginsChangedNotification notification)
    {
        _pluginsChanged();
        return Raise(nameof(OnClientPluginsChanged), notification);
    }

    public Task OnToolCallAssigned(ToolCallAssignedNotification notification)
    {
        _toolCallAssigned();
        return Raise(nameof(OnToolCallAssigned), notification);
    }

    public Task OnClientRegistered(ClientRegisteredNotification notification) => Raise(nameof(OnClientRegistered), notification);

    public Task OnClientRenamed(ClientRenamedNotification notification) => Raise(nameof(OnClientRenamed), notification);

    public Task OnClientRevoked(ClientRevokedNotification notification) => Raise(nameof(OnClientRevoked), notification);

    public Task OnGroupCreated(GroupCreatedNotification notification) => Raise(nameof(OnGroupCreated), notification);

    public Task OnGroupMembersChanged(GroupMembersChangedNotification notification) => Raise(nameof(OnGroupMembersChanged), notification);

    public Task OnGroupDeleted(GroupDeletedNotification notification) => Raise(nameof(OnGroupDeleted), notification);

    public Task OnGroupMessageReceived(GroupMessageReceivedNotification notification) => Raise(nameof(OnGroupMessageReceived), notification);

    public Task OnGroupAgentChanged(GroupAgentChangedNotification notification) => Raise(nameof(OnGroupAgentChanged), notification);

    public Task OnAgentRunStarted(AgentRunStartedNotification notification) => Raise(nameof(OnAgentRunStarted), notification);

    public Task OnExecutionPlanCreated(ExecutionPlanCreatedNotification notification) => Raise(nameof(OnExecutionPlanCreated), notification);

    public Task OnExecutionPlanGenerationFailed(ExecutionPlanGenerationFailedNotification notification) =>
        Raise(nameof(OnExecutionPlanGenerationFailed), notification);

    public Task OnAgentRunStatusChanged(AgentRunStatusChangedNotification notification) => Raise(nameof(OnAgentRunStatusChanged), notification);

    public Task OnPlanStepStatusChanged(PlanStepStatusChangedNotification notification) => Raise(nameof(OnPlanStepStatusChanged), notification);

    public Task OnAgentRunEnded(AgentRunEndedNotification notification) => Raise(nameof(OnAgentRunEnded), notification);

    public Task OnAccessChanged(AccessChangedNotification notification) => Raise(nameof(OnAccessChanged), notification);

    private Task Raise(string method, object payload)
    {
        _raise(new HubNotificationReceived(method, payload));
        return Task.CompletedTask;
    }
}
