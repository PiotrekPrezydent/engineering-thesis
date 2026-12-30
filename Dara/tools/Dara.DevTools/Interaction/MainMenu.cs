using Dara.DevTools.Commands;
using Dara.DevTools.Parts;

namespace Dara.DevTools.Interaction;

// the main menu: the commands of CommandRegistry (the same objects as on the command line, asking for what is missing)
// and the processes; q stops what the menu started, the parts of commands keep running
public sealed class MainMenu
{
    private readonly CommandRegistry _registry;
    private readonly PartContext _context;

    public MainMenu(CommandRegistry registry, PartContext context)
    {
        _registry = registry;
        _context = context;
    }

    public async Task RunAsync()
    {
        _context.Supervisor.ReportExits = true;
        IReadOnlyList<MenuItem> items =
        [
            .. _registry.Commands.Select(c => new MenuItem(c.Name, c.Summary, async () => await _registry.RunAsync(c, CommandLine.ForMenu(c.Name)))),
            new MenuItem("processes", "Processes: state, restart, stop, log", () => new ProcessesMenu(_context).RunAsync())
        ];
        await new Menu("Dara DevTools", _context.Prompt, () => items, isMain: true, _context.Redact).RunAsync();
        await StopAsync();
    }

    public async Task StopAsync()
    {
        if (_context.Supervisor.Entries.Any(e => e.StartedBy == Runtime.State.StartedBy.Menu))
        {
            _context.Say("stopping what the menu started");
            await _context.Supervisor.StopStartedByMenuAsync();
        }
    }
}
