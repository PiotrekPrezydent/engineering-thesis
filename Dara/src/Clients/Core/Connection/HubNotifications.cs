using Dara.Clients.Core.Events;
using Dara.Shared.Contracts;
using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.StateSnapshots;

namespace Dara.Clients.Core.Connection;

// every notification of the hub as an event of the client; a change of the plugins of this client also starts a
// synchronization of the plugins
internal sealed class HubNotifications : IAppHubClient
{
    private readonly Action<DaraClientEvent> _raise;
    private readonly Action _pluginsChanged;

    public HubNotifications(Action<DaraClientEvent> raise, Action pluginsChanged)
    {
        _raise = raise;
        _pluginsChanged = pluginsChanged;
    }

    public Task OnClientPluginsChanged(ClientPluginsChangedNotification notification)
    {
        _pluginsChanged();
        return Raise(nameof(OnClientPluginsChanged), notification);
    }

    public Task OnClientRenamed(ClientRenamedNotification notification) => Raise(nameof(OnClientRenamed), notification);

    public Task OnClientRevoked(ClientRevokedNotification notification) => Raise(nameof(OnClientRevoked), notification);

    public Task OnGroupCreated(GroupCreatedNotification notification) => Raise(nameof(OnGroupCreated), notification);

    public Task OnGroupMemberUpdated(GroupMemberSnapshot groupMemberSnapshot) => Raise(nameof(OnGroupMemberUpdated), groupMemberSnapshot);

    public Task OnGroupJoined(GroupSnapshot groupSnapshot) => Raise(nameof(OnGroupJoined), groupSnapshot);

    public Task OnGroupLeft(Guid groupId) => Raise(nameof(OnGroupLeft), groupId);

    public Task OnGroupMemberJoined(GroupMemberJoinedGroupNotification notification) => Raise(nameof(OnGroupMemberJoined), notification);

    public Task OnGroupMemberLeft(GroupMemberLeftGroupNotification notification) => Raise(nameof(OnGroupMemberLeft), notification);

    public Task OnGroupMessageReceived(GroupMessageReceivedNotification notification) => Raise(nameof(OnGroupMessageReceived), notification);

    public Task OnAgentRunStarted(AgentRunStartedNotification notification) => Raise(nameof(OnAgentRunStarted), notification);

    public Task OnExecutionPlanCreated(ExecutionPlanCreatedNotification notification) => Raise(nameof(OnExecutionPlanCreated), notification);

    public Task OnExecutionPlanGenerationFailed(ExecutionPlanGenerationFailedNotification notification) =>
        Raise(nameof(OnExecutionPlanGenerationFailed), notification);

    public Task OnExecutionPlanApproved(ExecutionPlanApprovedNotification notification) => Raise(nameof(OnExecutionPlanApproved), notification);

    public Task OnAgentRunRejected(AgentRunRejectedNotification notification) => Raise(nameof(OnAgentRunRejected), notification);

    public Task OnPlanStepStatusChanged(PlanStepStatusChangedNotification notification) => Raise(nameof(OnPlanStepStatusChanged), notification);

    public Task OnAgentRunEnded(AgentRunEndedNotification notification) => Raise(nameof(OnAgentRunEnded), notification);

    private Task Raise(string method, object payload)
    {
        _raise(new HubNotificationReceived(method, payload));
        return Task.CompletedTask;
    }
}
