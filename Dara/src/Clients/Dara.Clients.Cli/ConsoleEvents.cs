using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Connection;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Notifications;
using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Cli;

// the events of the client on the console, at once
public static class ConsoleEvents
{
    private static DateTime _lastPluginsChanged = DateTime.MinValue;

    public static void Print(DaraClientEvent clientEvent)
    {
        switch (clientEvent)
        {
            case HubNotificationReceived { Payload: ExecutionPlanCreatedNotification plan }:
                Console.WriteLine($"agent run {plan.AgentRunId} has a plan: ar {plan.AgentRunId} shows it");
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
            case ToolCallStarted started:
                Console.WriteLine($"tool call {started.ToolCallId}: {started.FunctionName} started");
                break;
            case ToolCallEnded { Succeeded: true } done:
                Console.WriteLine($"tool call {done.ToolCallId}: {done.FunctionName} done {done.ResultJson}");
                break;
            case ToolCallEnded failedStep:
                Console.WriteLine($"tool call {failedStep.ToolCallId}: {failedStep.FunctionName} failed: {failedStep.Error}");
                break;
            case ToolCallRejected rejected:
                Console.WriteLine($"tool call {rejected.ToolCallId}: {rejected.FunctionName} rejected: {rejected.Reason}");
                break;
            case ToolCallResultNotDelivered notDelivered:
                Console.WriteLine($"tool call {notDelivered.ToolCallId}: answer not delivered: {notDelivered.Reason}");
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

    // the installations as this client loaded them, with the methods the manifest lets it run
    public static void PrintPlugins(IReadOnlyList<InstallationView> installations, IReadOnlyList<ManifestEntryResponse> manifest)
    {
        if (installations.Count == 0)
            Console.WriteLine("no plugins on this client");

        foreach (var installation in installations)
        {
            var release = installation.InstalledReleaseId == installation.TargetReleaseId
                ? $"release {installation.TargetReleaseId}"
                : $"release {installation.InstalledReleaseId?.ToString() ?? "none"}, target {installation.TargetReleaseId}";
            Console.WriteLine($"plugin {installation.InstallationId} {installation.PluginName} {installation.State} ({release}) {installation.Error}");

            var methods = manifest.FirstOrDefault(p => p.PluginInstallationId == installation.InstallationId)?.Methods ?? [];
            foreach (var method in methods)
                Console.WriteLine($"  method {method.MethodKey} ({method.TypeFullName}.{method.MethodName})");
        }
    }

    // every step with its state, the values that went to the client and its result or reason
    public static void PrintRun(AgentRunResponse agentRun)
    {
        foreach (var step in agentRun.Steps)
            Console.WriteLine($"  {step.Number}. {step.ExecutorName}.{step.MethodKey} {step.SentArgumentsJson ?? step.ArgumentsJson} {step.Status} {step.ResultJson ?? step.FailureReason}");

        if (agentRun.Status == AgentRunStatuses.AwaitingApproval)
            Console.WriteLine($"approve: ap {agentRun.AgentRunId}, reject: rj {agentRun.AgentRunId}");
        else if (agentRun.Status == AgentRunStatuses.Executing)
            Console.WriteLine($"cancel: cr {agentRun.AgentRunId}");
    }
}
