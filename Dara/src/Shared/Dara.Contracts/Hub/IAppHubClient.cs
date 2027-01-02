using Dara.Contracts.Notifications;

namespace Dara.Contracts.Hub;

// what the server sends over the hub: signals only, a client reads the state over http, also after a reconnect
public interface IAppHubClient
{
    // to every client of the account
    Task OnClientRegistered(ClientRegisteredNotification notification);

    Task OnClientRenamed(ClientRenamedNotification notification);

    Task OnClientRevoked(ClientRevokedNotification notification);

    Task OnClientConnectionChanged(ClientConnectionChangedNotification notification);

    // to the owner
    Task OnGroupCreated(GroupCreatedNotification notification);

    // to the members, also to the one who left or was removed
    Task OnGroupMembersChanged(GroupMembersChangedNotification notification);

    Task OnGroupDeleted(GroupDeletedNotification notification);

    Task OnGroupMessageReceived(GroupMessageReceivedNotification notification);

    Task OnGroupDetailsChanged(GroupDetailsChangedNotification notification);

    Task OnGroupAgentChanged(GroupAgentChangedNotification notification);

    // to every client of the account
    Task OnClientPluginsChanged(ClientPluginsChangedNotification notification);

    // to the owner of the server
    Task OnStorageServerScanEnded(StorageServerScanEndedNotification notification);

    // to the author of the prompt and the participants of the run
    Task OnAgentRunStarted(AgentRunStartedNotification notification);

    // to the author, who decides about the plan, and the participants
    Task OnExecutionPlanCreated(ExecutionPlanCreatedNotification notification);

    // to the author, with the reason; the participants get OnAgentRunStatusChanged
    Task OnExecutionPlanGenerationFailed(ExecutionPlanGenerationFailedNotification notification);

    // to the author and the participants
    Task OnAgentRunStatusChanged(AgentRunStatusChangedNotification notification);

    // to the client that runs the call
    Task OnToolCallAssigned(ToolCallAssignedNotification notification);

    Task OnToolCallWithdrawn(ToolCallWithdrawnNotification notification);

    // to the author and the participants
    Task OnPlanStepStatusChanged(PlanStepStatusChangedNotification notification);

    // to the author and the participants
    Task OnAgentRunEnded(AgentRunEndedNotification notification);

    // to the subject of the granted or revoked relation
    Task OnAccessChanged(AccessChangedNotification notification);
}
