using Dara.DevTools.Logs;
using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.Interaction;

// the parts of the state: restart, stop or the end of the log of one, stop-all, clear (forget what has ended)
public sealed class ProcessesMenu
{
    private const int LogLines = 40;

    private const string Restart = "Restart";
    private const string Stop = "Stop";
    private const string StartAgain = "Start again";
    private const string ShowLog = "Show log";

    private readonly PartContext _context;
    private readonly PartStates _states;

    public ProcessesMenu(PartContext context)
    {
        _context = context;
        _states = new PartStates(context);
    }

    public async Task RunAsync()
    {
        await new Menu("Running parts", _context.Prompt, Items, redact: _context.Redact).RunAsync();
    }

    public IReadOnlyList<MenuItem> Items()
    {
        var supervisor = _context.Supervisor;
        supervisor.TryRefresh();
        return
        [
            .. supervisor.Entries.Select(e => new MenuItem(e.Part, PartStates.NameOf(e.Part), () => PartAsync(e)) { State = () => _states.Of(supervisor.Entry(e.Part) ?? e) }),
            new MenuItem("stop-all", "Stop all parts", () => supervisor.DownAsync(null)) { StartsGroup = true },
            new MenuItem("clear", "Clear stopped parts", () =>
            {
                supervisor.ClearEnded();
                return Task.CompletedTask;
            })
        ];
    }

    private async Task PartAsync(RunStateEntry entry)
    {
        var supervisor = _context.Supervisor;
        var running = supervisor.Running(entry.Part) is not null;
        string[] actions = running ? [Restart, Stop, ShowLog] : [StartAgain, ShowLog];
        var title = running ? $"Running since {entry.StartedAtUtc.ToLocalTime():HH:mm}." : "Not running.";
        if (!_context.Prompt.TryChoose(title, actions, a => a, out var action))
            return;

        if (action == ShowLog)
        {
            if (entry.LogFile is null)
                _context.Say($"{entry.Part} has no log file (its own window)");
            else
                await LogTail.ShowAsync(entry.LogFile, LogLines, follow: false, grep: null, _context.Redactor, _context.Prompt.Say, CancellationToken.None);
            return;
        }

        if (action == Stop)
        {
            await supervisor.StopAsync(entry.Part);
            return;
        }

        if (supervisor.Catalog.Find(entry.Part, entry.Details) is { } part)
            await supervisor.RestartAsync(part, running ? entry.Again(LaunchOptions.Default) : entry.Again(LaunchOptions.Default) with { StartedBy = StartedBy.Menu });
    }
}
