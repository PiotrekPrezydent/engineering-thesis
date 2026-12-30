namespace Dara.DevTools.Interaction;

// one line of status: the part, its kind, its state now, process, address, start, exit code and log
public sealed record StatusRow(string Part, string Kind, string State, int? Pid, string? Address, DateTime? Since, int? ExitCode, string? Log);
