using Dara.Clients.Core.Events;
using Dara.Clients.Core.Plugins;
using Dara.Shared.Contracts.Notifications;
using Dara.Shared.Contracts.Plugins;
using Dara.Shared.Contracts.StateSnapshots;

namespace Dara.Clients.Apps.CLI;

// the events of the client on the console, at once
public static class ConsoleEvents
{
    private static DateTime _lastPluginsChanged = DateTime.MinValue;

    public static void Print(DaraClientEvent clientEvent)
    {
        switch (clientEvent)
        {
            case HubNotificationReceived { Payload: ExecutionPlanCreatedNotification plan }:
                Console.WriteLine($"plan of agent run {plan.AgentRunId} in group {plan.GroupId}:");
                PrintPlan(plan.AgentRunId, plan.Steps);
                break;
            case HubNotificationReceived { Payload: PlanStepStatusChangedNotification step }:
                Console.WriteLine($"agent run {step.AgentRunId}: step {step.Number} {step.Status}");
                break;
            case HubNotificationReceived { Payload: AgentRunEndedNotification run }:
                Console.WriteLine($"agent run {run.AgentRunId} ended: {run.Status} {run.FailureReason}");
                break;
            case HubNotificationReceived { Payload: ClientPluginsChangedNotification }:
                // one change often comes as several signals
                if (DateTime.UtcNow - _lastPluginsChanged > TimeSpan.FromSeconds(2))
                    Console.WriteLine("the plugins of this client changed");
                _lastPluginsChanged = DateTime.UtcNow;
                break;
            case HubNotificationReceived notification:
                Console.WriteLine($"{notification.Method}: {notification.Payload}");
                break;
            case ConnectionChanged { State: DaraConnectionState.Connected }:
                Console.WriteLine("connected");
                break;
            case ConnectionChanged connection:
                Console.WriteLine($"connection {connection.State.ToString().ToLowerInvariant()} {connection.Detail}");
                break;
            case PluginLoaded { Functions.Count: 0 }:
                break;
            case PluginLoaded loaded:
                Console.WriteLine($"plugin {loaded.PluginName} loaded (release {loaded.ReleaseId}): {string.Join(", ", loaded.Functions)}");
                break;
            case PluginFailed failed:
                Console.WriteLine($"plugin {failed.PluginName} failed (release {failed.ReleaseId}): {failed.Reason}");
                break;
            case PluginRemoved removed:
                Console.WriteLine($"plugin {removed.PluginName} removed");
                break;
            case PluginSyncFailed syncFailed:
                Console.WriteLine($"plugins not synchronized: {syncFailed.Reason}");
                break;
            case StepStarted started:
                Console.WriteLine($"step {started.StepId}: {started.FunctionName} started");
                break;
            case StepEnded { Succeeded: true } done:
                Console.WriteLine($"step {done.StepId}: {done.FunctionName} done {done.ResultJson}");
                break;
            case StepEnded failedStep:
                Console.WriteLine($"step {failedStep.StepId}: {failedStep.FunctionName} failed: {failedStep.Error}");
                break;
            case StepRejected rejected:
                Console.WriteLine($"step {rejected.StepId}: {rejected.FunctionName} rejected: {rejected.Reason}");
                break;
            case StepResultNotDelivered notDelivered:
                Console.WriteLine($"step {notDelivered.StepId}: result not delivered: {notDelivered.Reason}");
                break;
            case SessionEnded ended:
                Console.WriteLine($"the session ended: {ended.Reason}");
                Console.WriteLine("Get a new code in the account panel and sign in with: login <code>");
                break;
            default:
                Console.WriteLine(clientEvent);
                break;
        }
    }

    // the installations as this client loaded them, with the ids of the functions the server sends in steps
    public static void PrintPlugins(IReadOnlyList<InstallationView> installations, IReadOnlyList<ClientPluginDto> plugins)
    {
        if (installations.Count == 0)
            Console.WriteLine("no plugins on this client");

        foreach (var installation in installations)
        {
            var release = installation.InstalledReleaseId == installation.TargetReleaseId
                ? $"release {installation.TargetReleaseId}"
                : $"release {installation.InstalledReleaseId?.ToString() ?? "none"}, target {installation.TargetReleaseId}";
            Console.WriteLine($"plugin {installation.InstallationId} {installation.PluginName} {installation.State} ({release}) enabled: {installation.IsEnabled} {installation.Error}");

            var functions = plugins.FirstOrDefault(p => p.PluginInstallationId == installation.InstallationId)?.Functions ?? [];
            foreach (var function in functions)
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
