using Dara.Contracts.Hub;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Web.Live;

// the 17 signals of the hub as C# events for the pages; a signal carries no state, a page reads what it shows again over
// http. Every method is registered on the connection by its name in IAppHubClient
public sealed class PanelHubEvents(ILogger<PanelHubEvents> logger) : IAppHubClient
{
    public event Action<ClientRegisteredNotification>? ClientRegistered;
    public event Action<ClientRenamedNotification>? ClientRenamed;
    public event Action<ClientRevokedNotification>? ClientRevoked;
    public event Action<GroupCreatedNotification>? GroupCreated;
    public event Action<GroupMembersChangedNotification>? GroupMembersChanged;
    public event Action<GroupDeletedNotification>? GroupDeleted;
    public event Action<GroupMessageReceivedNotification>? GroupMessageReceived;
    public event Action<GroupAgentChangedNotification>? GroupAgentChanged;
    public event Action<ClientPluginsChangedNotification>? ClientPluginsChanged;
    public event Action<AgentRunStartedNotification>? AgentRunStarted;
    public event Action<ExecutionPlanCreatedNotification>? ExecutionPlanCreated;
    public event Action<ExecutionPlanGenerationFailedNotification>? ExecutionPlanGenerationFailed;
    public event Action<AgentRunStatusChangedNotification>? AgentRunStatusChanged;
    public event Action<ToolCallAssignedNotification>? ToolCallAssigned;
    public event Action<PlanStepStatusChangedNotification>? PlanStepStatusChanged;
    public event Action<AgentRunEndedNotification>? AgentRunEnded;
    public event Action<AccessChangedNotification>? AccessChanged;

    // every method of IAppHubClient on one new connection
    public void Register(HubConnection connection)
    {
        connection.On<ClientRegisteredNotification>(nameof(IAppHubClient.OnClientRegistered), OnClientRegistered);
        connection.On<ClientRenamedNotification>(nameof(IAppHubClient.OnClientRenamed), OnClientRenamed);
        connection.On<ClientRevokedNotification>(nameof(IAppHubClient.OnClientRevoked), OnClientRevoked);
        connection.On<GroupCreatedNotification>(nameof(IAppHubClient.OnGroupCreated), OnGroupCreated);
        connection.On<GroupMembersChangedNotification>(nameof(IAppHubClient.OnGroupMembersChanged), OnGroupMembersChanged);
        connection.On<GroupDeletedNotification>(nameof(IAppHubClient.OnGroupDeleted), OnGroupDeleted);
        connection.On<GroupMessageReceivedNotification>(nameof(IAppHubClient.OnGroupMessageReceived), OnGroupMessageReceived);
        connection.On<GroupAgentChangedNotification>(nameof(IAppHubClient.OnGroupAgentChanged), OnGroupAgentChanged);
        connection.On<ClientPluginsChangedNotification>(nameof(IAppHubClient.OnClientPluginsChanged), OnClientPluginsChanged);
        connection.On<AgentRunStartedNotification>(nameof(IAppHubClient.OnAgentRunStarted), OnAgentRunStarted);
        connection.On<ExecutionPlanCreatedNotification>(nameof(IAppHubClient.OnExecutionPlanCreated), OnExecutionPlanCreated);
        connection.On<ExecutionPlanGenerationFailedNotification>(nameof(IAppHubClient.OnExecutionPlanGenerationFailed),
            OnExecutionPlanGenerationFailed);
        connection.On<AgentRunStatusChangedNotification>(nameof(IAppHubClient.OnAgentRunStatusChanged), OnAgentRunStatusChanged);
        connection.On<ToolCallAssignedNotification>(nameof(IAppHubClient.OnToolCallAssigned), OnToolCallAssigned);
        connection.On<PlanStepStatusChangedNotification>(nameof(IAppHubClient.OnPlanStepStatusChanged), OnPlanStepStatusChanged);
        connection.On<AgentRunEndedNotification>(nameof(IAppHubClient.OnAgentRunEnded), OnAgentRunEnded);
        connection.On<AccessChangedNotification>(nameof(IAppHubClient.OnAccessChanged), OnAccessChanged);
    }

    public Task OnClientRegistered(ClientRegisteredNotification notification) => Raise(ClientRegistered, notification);

    public Task OnClientRenamed(ClientRenamedNotification notification) => Raise(ClientRenamed, notification);

    public Task OnClientRevoked(ClientRevokedNotification notification) => Raise(ClientRevoked, notification);

    public Task OnGroupCreated(GroupCreatedNotification notification) => Raise(GroupCreated, notification);

    public Task OnGroupMembersChanged(GroupMembersChangedNotification notification) => Raise(GroupMembersChanged, notification);

    public Task OnGroupDeleted(GroupDeletedNotification notification) => Raise(GroupDeleted, notification);

    public Task OnGroupMessageReceived(GroupMessageReceivedNotification notification) => Raise(GroupMessageReceived, notification);

    public Task OnGroupAgentChanged(GroupAgentChangedNotification notification) => Raise(GroupAgentChanged, notification);

    public Task OnClientPluginsChanged(ClientPluginsChangedNotification notification) => Raise(ClientPluginsChanged, notification);

    public Task OnAgentRunStarted(AgentRunStartedNotification notification) => Raise(AgentRunStarted, notification);

    public Task OnExecutionPlanCreated(ExecutionPlanCreatedNotification notification) => Raise(ExecutionPlanCreated, notification);

    public Task OnExecutionPlanGenerationFailed(ExecutionPlanGenerationFailedNotification notification) =>
        Raise(ExecutionPlanGenerationFailed, notification);

    public Task OnAgentRunStatusChanged(AgentRunStatusChangedNotification notification) => Raise(AgentRunStatusChanged, notification);

    public Task OnToolCallAssigned(ToolCallAssignedNotification notification) => Raise(ToolCallAssigned, notification);

    public Task OnPlanStepStatusChanged(PlanStepStatusChangedNotification notification) => Raise(PlanStepStatusChanged, notification);

    public Task OnAgentRunEnded(AgentRunEndedNotification notification) => Raise(AgentRunEnded, notification);

    public Task OnAccessChanged(AccessChangedNotification notification) => Raise(AccessChanged, notification);

    // a page that throws in its handler must not break the connection or the other pages
    private Task Raise<T>(Action<T>? handlers, T notification)
    {
        if (handlers is null)
            return Task.CompletedTask;

        foreach (var handler in handlers.GetInvocationList().Cast<Action<T>>())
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
