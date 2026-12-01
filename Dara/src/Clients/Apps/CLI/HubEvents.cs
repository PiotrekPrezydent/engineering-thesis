using Dara.Shared.Contracts;
using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.Plugins;
using Dara.Shared.Contracts.StateSnapshots;

namespace Dara.Clients.Apps.CLI;

// the notifications of the hub on the console; steps of plans come by hand (DaraConnection, ClientMethods.ExecuteStep)
public class HubEvents : IAppHubClient
{
    // the cli has no plugin runtime yet (TASK-ENG-047), it only says that its plugins changed
    public async Task OnClientPluginsChanged(ClientPluginsChangedNotification notification)
    {
        Console.WriteLine($"{nameof(OnClientPluginsChanged)}: the plugins of this client changed (mp shows them)");
    }

    public async Task OnClientRenamed(ClientRenamedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnClientRevoked(ClientRevokedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnGroupCreated(GroupCreatedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnGroupMemberUpdated(GroupMemberSnapshot groupMemberSnapshot)
    {
        Console.WriteLine(groupMemberSnapshot);
    }

    public async Task OnGroupJoined(GroupSnapshot groupSnapshot)
    {
        Console.WriteLine(groupSnapshot);
    }

    public async Task OnGroupLeft(Guid groupId)
    {
        Console.WriteLine(groupId);
    }

    public async Task OnGroupMemberJoined(GroupMemberJoinedGroupNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnGroupMemberLeft(GroupMemberLeftGroupNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnGroupMessageReceived(GroupMessageReceivedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnAgentRunStarted(AgentRunStartedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnExecutionPlanCreated(ExecutionPlanCreatedNotification notification)
    {
        Console.WriteLine($"plan of agent run {notification.AgentRunId} in group {notification.GroupId}:");
        PrintPlan(notification.AgentRunId, notification.Steps);
    }

    public async Task OnExecutionPlanGenerationFailed(ExecutionPlanGenerationFailedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnExecutionPlanApproved(ExecutionPlanApprovedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public async Task OnAgentRunRejected(AgentRunRejectedNotification notification)
    {
        Console.WriteLine(notification);
    }

    public Task OnPlanStepStatusChanged(PlanStepStatusChangedNotification notification)
    {
        Console.WriteLine($"agent run {notification.AgentRunId}: step {notification.Number} {notification.Status}");
        return Task.CompletedTask;
    }

    public Task OnAgentRunEnded(AgentRunEndedNotification notification)
    {
        Console.WriteLine($"agent run {notification.AgentRunId} ended: {notification.Status} {notification.FailureReason}");
        return Task.CompletedTask;
    }

    public static void PrintPlugins(IReadOnlyList<ClientPluginDto> plugins)
    {
        foreach (var plugin in plugins)
        {
            Console.WriteLine($"plugin {plugin.PluginInstallationId} {plugin.PluginName} release {plugin.ReleaseId} enabled: {plugin.IsEnabled}");
            foreach (var function in plugin.Functions)
                Console.WriteLine($"  function {function.FunctionId} {function.TypeName}.{function.MethodName}");
        }
    }

    public static void PrintPlan(Guid agentRunId, IReadOnlyList<PlanStepSnapshot> steps)
    {
        foreach (var step in steps)
            Console.WriteLine($"  {step.Number}. {step.ParticipantName}.{step.FunctionName} {step.ArgumentsJson}");

        Console.WriteLine($"approve: ap {agentRunId}, reject: rj {agentRunId}");
    }

    // every step with its state, the values that went to the client and its result or reason
    public static void PrintRun(AgentRunSnapshot agentRun)
    {
        foreach (var step in agentRun.Steps)
            Console.WriteLine($"  {step.Number}. {step.ParticipantName}.{step.FunctionName} {step.SentArgumentsJson ?? step.ArgumentsJson} {step.Status} {step.ResultJson ?? step.FailureReason}");

        if (agentRun.Status == "AwaitingApproval")
            Console.WriteLine($"approve: ap {agentRun.AgentRunId}, reject: rj {agentRun.AgentRunId}");
        else if (agentRun.Status == "Executing")
            Console.WriteLine($"cancel: cr {agentRun.AgentRunId}");
    }
}