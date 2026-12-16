using Dara.DevTools.Parts;

namespace Dara.DevTools.Runtime.State;

// who started a part: the menu stops what it started when it ends, a command leaves it running
public enum StartedBy
{
    Command,
    Menu
}

// one part in state.json: its process (a number and the start time, because numbers come back), its log, and for a job
// or a container the end of its last run
public sealed record RunStateEntry(
    string Part,
    PartKind Kind,
    LaunchMode Mode,
    StartedBy StartedBy,
    int? ProcessId,
    DateTime StartedAtUtc,
    string? LogFile)
{
    public int? ExitCode { get; init; }
    public DateTime? EndedAtUtc { get; init; }
    public string? Address { get; init; }

    // what a client needs to start again (account, name, mode of the plugins), never a secret
    public Dictionary<string, string>? Details { get; init; }
}
