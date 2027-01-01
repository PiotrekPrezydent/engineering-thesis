using Dara.DevTools.Commands;
using Dara.DevTools.Parts;

namespace Dara.DevTools.Interaction;

// the main menu: what is used most on top, the rest in submenus. Its items run the commands of CommandRegistry (the same
// objects as on the command line, asking for what is missing); Quit stops what the menu started, the parts of commands
// keep running
public sealed class MainMenu
{
    private readonly CommandRegistry _registry;
    private readonly PartContext _context;
    private readonly Lazy<Task> _stop;

    public MainMenu(CommandRegistry registry, PartContext context)
    {
        _registry = registry;
        _context = context;
        // Quit and Ctrl+C at the same time stop the parts once
        _stop = new Lazy<Task>(StopPartsAsync);
        Items =
        [
            Item("all", "Start everything", "up", "all"),
            Item("client", "Run new CLI client", "client", "--new"),
            new MenuItem("processes", "Show running parts", () => new ProcessesMenu(context).RunAsync()),
            Item("logs", "Open logs", "logs"),
            Item("down", "Stop everything", "down"),
            new MenuItem("up", "More start options",
            [
                Item("backend", "Start server and panel", "up", "backend"),
                Item("infra", "Start database only", "up", "infra"),
                Item("restart", "Restart one part", "restart")
            ])
            { StartsGroup = true },
            new MenuItem("clients", "More client options",
            [
                Item("existing-client", "Run existing CLI client", "client"),
                Item("reload-clients", "Rebuild and restart clients", "reload-clients")
            ]),
            new MenuItem("tools", "More tools",
            [
                Item("plugins", "Try plugins", "plugins"),
                Item("check", "Check the setup", "check"),
                Item("setup", "Create settings files", "setup"),
                Item("status", "Show full status", "status"),
                Item("test", "Run paid AI tests", "test")
            ])
        ];
    }

    public IReadOnlyList<MenuItem> Items { get; }

    public async Task RunAsync()
    {
        _context.Supervisor.ReportExits = true;
        _context.Prompt.Overview = new PartStates(_context).Overview;
        await new Menu("Dara DevTools", _context.Prompt, () =>
        {
            _context.Supervisor.TryRefresh();
            return Items;
        }, isMain: true, _context.Redact).RunAsync();
        await StopAsync();
    }

    public Task StopAsync()
    {
        return _stop.Value;
    }

    private async Task StopPartsAsync()
    {
        _context.Prompt.Close();
        if (_context.Supervisor.Entries.Any(e => e.StartedBy == Runtime.State.StartedBy.Menu))
        {
            _context.Say("stopping what the menu started");
            await _context.Supervisor.StopStartedByMenuAsync();
        }
    }

    private MenuItem Item(string command, string label, params string[] args)
    {
        return new MenuItem(command, label, async () => await _registry.RunAsync(_registry.Find(args[0])!, CommandLine.ForMenu(args)));
    }
}
