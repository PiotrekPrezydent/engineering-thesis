using Dara.DevTools.Parts;

namespace Dara.DevTools.Runtime.State;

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

    // false: the api under dotnet run (--no-watch)
    public bool Watch { get; init; } = true;

    // the options of its last start, for a start the tool makes by itself (after the migrations, in the menu)
    public LaunchOptions Again(LaunchOptions options)
    {
        return options with { Watch = Watch, Window = Mode == LaunchMode.Window, StartedBy = StartedBy };
    }

    // what a client needs to start again (account, name, mode of the plugins), never a secret
    public Dictionary<string, string>? Details { get; init; }
}
