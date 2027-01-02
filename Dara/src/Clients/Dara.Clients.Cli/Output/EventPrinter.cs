using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Connection;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Contracts.Notifications;

namespace Dara.Clients.Cli.Output;

// every event of the client as one sentence with the ids and the command that shows more; the hub only brings signals,
// the data comes from the commands
public sealed class EventPrinter(ConsoleOutput output, Func<Guid?> ownClientId)
{
    private DateTime _lastPluginsChanged = DateTime.MinValue;

    public void Print(DaraClientEvent clientEvent)
    {
        if (Describe(clientEvent) is { } line)
            output.Line(line);
    }

    private string? Describe(DaraClientEvent clientEvent)
    {
        return clientEvent switch
        {
            HubNotificationReceived { Payload: var payload } notification => DescribeSignal(notification.Method, payload),
            ConnectionChanged { State: DaraConnectionState.Connected } => "connected",
            ConnectionChanged connection =>
                $"connection {connection.State.ToString().ToLowerInvariant()}{(connection.Detail is null ? "" : $": {connection.Detail}")}",
            SessionEnded { Code: null } => "signed out",
            SessionEnded ended => $"the session ended ({ended.Code}): {ended.Reason}; {ProblemPrinter.SignInHint}",
            // a release whose methods are all disabled has nothing to show
            PluginLoaded { Functions.Count: 0 } => null,
            PluginLoaded loaded =>
                $"plugin {loaded.PluginName} loaded (release {loaded.ReleaseId}, {Mode(loaded.Execution)}): {string.Join(", ", loaded.Functions)}",
            PluginFailed failed => $"plugin {failed.PluginName} failed (release {failed.ReleaseId}): {failed.Reason}",
            PluginRemoved removed => $"plugin {removed.PluginName} removed",
            PluginSyncFailed syncFailed => $"plugins not synchronized: {syncFailed.Reason}",
            PluginProcessExited { WillRestart: true } exited =>
                $"the process of plugin {exited.PluginName} ended (exit code {exited.ExitCode}); the next call starts it again",
            PluginProcessExited exited =>
                $"the process of plugin {exited.PluginName} ended too often (exit code {exited.ExitCode}); mp sync tries it again",
            ToolCallStarted started => $"tool call {started.ToolCallId}: {started.FunctionName} started",
            ToolCallEnded { Succeeded: true } done => $"tool call {done.ToolCallId}: {done.FunctionName} done {done.ResultJson}",
            ToolCallEnded failed => $"tool call {failed.ToolCallId}: {failed.FunctionName} failed: {failed.Error}",
            ToolCallInterrupted interrupted =>
                $"tool call {interrupted.ToolCallId}: {interrupted.FunctionName} interrupted, the next session reports it to the server",
            ToolCallRejected rejected => $"tool call {rejected.ToolCallId}: {rejected.FunctionName} rejected: {rejected.Reason}",
            ToolCallResultNotDelivered notDelivered =>
                $"tool call {notDelivered.ToolCallId}: the answer did not reach the server: {notDelivered.Reason}",
            _ => clientEvent.ToString()
        };
    }

    private string? DescribeSignal(string method, object payload)
    {
        return payload switch
        {
            ClientRegisteredNotification n => $"client {n.Name} ({n.Kind}) registered in the account: client show {n.ClientId}",
            ClientRenamedNotification n => $"client {n.ClientId} renamed to {n.Name}",
            ClientRevokedNotification n => $"client {n.ClientId} revoked",
            // client list shows who is connected; a line for every start of another device would only disturb
            ClientConnectionChangedNotification => null,
            GroupCreatedNotification n => $"group {n.Name} created: group show {n.GroupId}",
            GroupMembersChangedNotification n => $"group {n.GroupId}: member {n.MemberId} {n.Change.ToLowerInvariant()}: group show {n.GroupId}",
            GroupDeletedNotification n => $"group {n.GroupId} deleted",
            GroupMessageReceivedNotification { AgentRunId: { } run } n =>
                $"group {n.GroupId}: a message of the {n.Channel.ToLowerInvariant()} channel starts agent run {run}: run show {run}",
            GroupMessageReceivedNotification n =>
                $"group {n.GroupId}: a new {n.Channel.ToLowerInvariant()} message: group messages {n.GroupId}",
            GroupDetailsChangedNotification n => $"group {n.GroupId} has another name or owner: group show {n.GroupId}",
            GroupAgentChangedNotification n => $"the agent of group {n.GroupId} changed: group agent {n.GroupId}",
            ClientPluginsChangedNotification n => PluginsChanged(n.ClientId),
            StorageServerScanEndedNotification n => $"the scan of file server {n.ServerId} ended, its result is in the panel",
            AgentRunStartedNotification n => $"agent run {n.AgentRunId} started in group {n.GroupId}: run show {n.AgentRunId}",
            ExecutionPlanCreatedNotification n => $"agent run {n.AgentRunId} has a plan",
            ExecutionPlanGenerationFailedNotification n => $"agent run {n.AgentRunId} got no plan: {n.Reason}",
            AgentRunStatusChangedNotification n => $"agent run {n.AgentRunId}: {n.Status}",
            ToolCallAssignedNotification n => $"tool call {n.ToolCallId} assigned to this client: call show {n.ToolCallId}",
            ToolCallWithdrawnNotification n => $"tool call {n.ToolCallId} withdrawn by the server: call show {n.ToolCallId}",
            PlanStepStatusChangedNotification n => $"agent run {n.AgentRunId}: step {n.Number} {n.Status}",
            AgentRunEndedNotification n =>
                $"agent run {n.AgentRunId} ended: {n.Status}{(n.FailureReason is null ? "" : $" ({n.FailureReason})")}: run show {n.AgentRunId}",
            AccessChangedNotification n => $"access to {n.ResourceType} {n.ResourceId} changed: access mine",
            _ => $"{method}: {payload}"
        };
    }

    // one change often comes as several signals; the plugins of another client of the account are for the panel
    private string? PluginsChanged(Guid clientId)
    {
        if (clientId != ownClientId())
            return null;

        var now = DateTime.UtcNow;
        var repeated = now - _lastPluginsChanged < TimeSpan.FromSeconds(2);
        _lastPluginsChanged = now;
        return repeated ? null : "the plugins of this client changed: mp";
    }

    private static string Mode(PluginExecutionMode execution)
    {
        return execution == PluginExecutionMode.IsolatedConsole ? "own console" : "in this process";
    }
}
