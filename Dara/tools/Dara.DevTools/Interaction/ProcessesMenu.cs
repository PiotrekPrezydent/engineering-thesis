using Dara.DevTools.Logs;
using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.Interaction;

// the parts of the state: restart, stop or the end of the log of one, stop-all, clear (forget what has ended)
public sealed class ProcessesMenu
{
    private const int LogLines = 40;

    private readonly PartContext _context;

    public ProcessesMenu(PartContext context)
    {
        _context = context;
    }

    public async Task RunAsync()
    {
        await new Menu("Processes", _context.Prompt, Items, redact: _context.Redact).RunAsync();
    }

    private IReadOnlyList<MenuItem> Items()
    {
        var supervisor = _context.Supervisor;
        supervisor.TryRefresh();
        return
        [
            .. supervisor.Entries.Select(e => new MenuItem(e.Part, Describe(e), () => PartAsync(e))),
            new MenuItem("stop-all", "Stop every part", () => supervisor.DownAsync(null)),
            new MenuItem("clear", "Forget the parts that have ended", () =>
            {
                supervisor.ClearEnded();
                return Task.CompletedTask;
            })
        ];
    }

    private string Describe(RunStateEntry entry)
    {
        var process = _context.Supervisor.Running(entry.Part);
        return process is not null ? $"{entry.Part}: {process.Describe()}"
            : entry.ExitCode is { } code ? $"{entry.Part}: ended ({code})"
            : $"{entry.Part}: not running";
    }

    private async Task PartAsync(RunStateEntry entry)
    {
        var supervisor = _context.Supervisor;
        var running = supervisor.Running(entry.Part) is not null;
        string[] actions = running ? ["restart", "stop", "log"] : ["start again", "log"];
        if (!_context.Prompt.TryChoose(Describe(entry), actions, a => a, out var action))
            return;

        if (action == "log")
        {
            if (entry.LogFile is null)
                _context.Say($"{entry.Part} has no log file (its own window)");
            else
                await LogTail.ShowAsync(entry.LogFile, LogLines, follow: false, grep: null, _context.Redactor, Console.Out, CancellationToken.None);
            return;
        }

        if (action == "stop")
        {
            await supervisor.StopAsync(entry.Part);
            return;
        }

        if (supervisor.Catalog.Find(entry.Part, entry.Details) is { } part)
            await supervisor.RestartAsync(part, running ? entry.Again(LaunchOptions.Default) : entry.Again(LaunchOptions.Default) with { StartedBy = StartedBy.Menu });
    }
}
