using Dara.DevTools.Parts;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Interaction;

// one line of status: the part, its kind, its state now, process, address, start, exit code and log
public sealed record StatusRow(string Part, string Kind, string State, int? Pid, string? Address, DateTime? Since, int? ExitCode, string? Log);

// the table of status: the parts in the state of the tool and the servers that answer without it
public static class StatusTable
{
    public static async Task<IReadOnlyList<StatusRow>> RowsAsync(PartContext context)
    {
        var supervisor = context.Supervisor;
        var rows = new List<StatusRow>();
        foreach (var entry in supervisor.Entries)
        {
            var part = supervisor.Catalog.Find(entry.Part, entry.Details);
            var process = supervisor.Running(entry.Part);
            var state = part is null ? HealthState.Unknown : await part.ProbeAsync(context, process, CancellationToken.None);
            rows.Add(new StatusRow(entry.Part, entry.Kind.ToString(), state.ToString(), process?.ProcessId, entry.Address,
                entry.StartedAtUtc.ToLocalTime(), entry.ExitCode, entry.LogFile is null ? null : context.Paths.Show(entry.LogFile)));
        }

        // a server started by an IDE or another tool
        foreach (var part in supervisor.Catalog.All.Where(p => p.Kind == PartKind.Service && supervisor.Entry(p.Name) is null))
        {
            var state = await part.ProbeAsync(context, null, CancellationToken.None);
            if (state != HealthState.Stopped)
                rows.Add(new StatusRow(part.Name, part.Kind.ToString(), $"{state} (not started by the tool)", null, part.Address(context)?.ToString(),
                    null, null, null));
        }

        return rows;
    }

    public static void Print(IReadOnlyList<StatusRow> rows, string? seed, Prompt prompt)
    {
        if (rows.Count == 0)
        {
            prompt.Say("no parts; up backend starts the server");
            return;
        }

        string[] header = ["part", "kind", "state", "pid", "address", "since", "exit", "log"];
        var cells = rows.Select(r => new[]
        {
            r.Part, r.Kind, r.State, r.Pid?.ToString() ?? "-", r.Address ?? "-", r.Since?.ToString("HH:mm:ss") ?? "-",
            r.ExitCode?.ToString() ?? "-", r.Log ?? "-"
        }).ToList();
        var widths = header.Select((h, i) => Math.Max(h.Length, cells.Max(c => c[i].Length))).ToArray();
        prompt.Say(string.Join("  ", header.Select((h, i) => h.PadRight(widths[i]))).TrimEnd());
        foreach (var row in cells)
            prompt.Say(string.Join("  ", row.Select((c, i) => c.PadRight(widths[i]))).TrimEnd());

        if (seed is not null)
            prompt.Say($"seed data of the databases: {seed}");
    }
}
