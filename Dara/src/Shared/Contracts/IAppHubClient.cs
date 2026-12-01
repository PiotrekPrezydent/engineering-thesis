using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.StateSnapshots;

namespace Dara.Shared.Contracts;

public interface IAppHubClient
{
    public Task OnClientRenamed(ClientRenamedNotification notification);

    public Task OnClientRevoked(ClientRevokedNotification notification);
    
    public Task OnGroupCreated(GroupCreatedNotification notification);

    public Task OnGroupMemberUpdated(GroupMemberSnapshot groupMemberSnapshot);
    
    public Task OnGroupJoined(GroupSnapshot groupSnapshot);
    
    public Task OnGroupLeft(Guid groupId);
    
    public Task OnGroupMemberJoined(GroupMemberJoinedGroupNotification notification);
    
    public Task OnGroupMemberLeft(GroupMemberLeftGroupNotification notification);

    public Task OnGroupMessageReceived(GroupMessageReceivedNotification notification);

    // the plugins of the client changed, it reads them over http
    public Task OnClientPluginsChanged(ClientPluginsChangedNotification notification);

    // agent run notifications go only to the author of the prompt
    public Task OnAgentRunStarted(AgentRunStartedNotification notification);

    public Task OnExecutionPlanCreated(ExecutionPlanCreatedNotification notification);

    public Task OnExecutionPlanGenerationFailed(ExecutionPlanGenerationFailedNotification notification);

    public Task OnExecutionPlanApproved(ExecutionPlanApprovedNotification notification);

    public Task OnAgentRunRejected(AgentRunRejectedNotification notification);

    public Task OnPlanStepStatusChanged(PlanStepStatusChangedNotification notification);

    public Task OnAgentRunEnded(AgentRunEndedNotification notification);

    // a step of a plan comes by hand (ClientMethods.ExecuteStep), a method with a result cannot be in this interface
}
