using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.Connection;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Events.ToolCalls;

namespace Dara.Clients.Desktop.Device;

// the last events of the client as lines for the user, the newest first; a tool call is one line from its start to its
// end. The events come on threads of the client, so a view gets a copy
public sealed class ActivityLog(TimeProvider time)
{
    public const int Limit = 100;
    private const string Success = "success", Warning = "warning", Danger = "danger", Neutral = "neutral";

    private readonly Lock _gate = new();
    private readonly List<ActivityEntry> _entries = [];

    public IReadOnlyList<ActivityEntry> Entries
    {
        get
        {
            lock (_gate)
                return [.. _entries];
        }
    }

    public void Clear()
    {
        lock (_gate)
            _entries.Clear();
    }

    public void Add(DaraClientEvent seen)
    {
        switch (seen)
        {
            case ConnectionChanged { State: DaraConnectionState.Connected }:
                Add("Connected to the server", "Connected", Success);
                break;
            case ConnectionChanged { State: DaraConnectionState.Reconnecting } lost:
                AddOnce("The server does not answer, the device keeps trying", "Reconnecting", Warning, lost.Detail);
                break;
            case SessionEnded { Code: not null } ended:
                Add("The server ended the session of this device", "Signed out", Danger, ended.Reason);
                break;
            case PluginLoaded loaded:
                Add($"{loaded.PluginName} is ready", "Plugin ready", Success, string.Join('\n', loaded.Functions));
                break;
            case PluginFailed failed:
                Add($"{failed.PluginName} did not start", "Plugin failed", Danger, failed.Reason);
                break;
            case PluginRemoved removed:
                Add($"{removed.PluginName} was uninstalled", "Plugin removed", Neutral);
                break;
            case PluginSyncFailed failed:
                Add("The list of the plugins could not be read", "Plugins", Warning, failed.Reason);
                break;
            case PluginProcessExited exited:
                Add($"The process of {exited.PluginName} ended with code {exited.ExitCode}", "Plugin stopped", exited.WillRestart ? Warning : Danger);
                break;
            case ToolCallStarted started:
                Add(started.FunctionName, "Running", Warning, null, started.ToolCallId);
                break;
            case ToolCallEnded ended:
                Finish(ended.ToolCallId, ended.FunctionName, ended.Succeeded ? "Completed" : "Failed", ended.Succeeded ? Success : Danger,
                    ended.Succeeded ? ended.ResultJson : ended.Error);
                break;
            case ToolCallInterrupted interrupted:
                Finish(interrupted.ToolCallId, interrupted.FunctionName, "Interrupted", Warning, "The connection of this device ended first.");
                break;
            case ToolCallRejected rejected:
                Finish(rejected.ToolCallId, rejected.FunctionName, "Rejected", Danger, rejected.Reason);
                break;
            case ToolCallResultNotDelivered lost:
                Finish(lost.ToolCallId, null, "Not delivered", Danger, lost.Reason);
                break;
        }
    }

    // the same trouble again and again is one line with the time of its start
    private void AddOnce(string text, string label, string tone, string? detail)
    {
        lock (_gate)
        {
            if (_entries.Count == 0 || _entries[0].Text != text)
                Add(text, label, tone, detail);
        }
    }

    private void Add(string text, string label, string tone, string? detail = null, Guid? toolCallId = null)
    {
        lock (_gate)
        {
            _entries.Insert(0, new ActivityEntry(time.GetLocalNow(), text, label, tone, detail, toolCallId));
            if (_entries.Count > Limit)
                _entries.RemoveAt(Limit);
        }
    }

    // the line of the call keeps its place and its time; a call whose start is not here any more gets a new line
    private void Finish(Guid toolCallId, string? functionName, string label, string tone, string? detail)
    {
        lock (_gate)
        {
            var at = _entries.FindIndex(e => e.ToolCallId == toolCallId);
            if (at >= 0)
                _entries[at] = _entries[at] with { Label = label, Tone = tone, Detail = detail };
            else
                Add(functionName ?? "A tool call", label, tone, detail, toolCallId);
        }
    }
}
