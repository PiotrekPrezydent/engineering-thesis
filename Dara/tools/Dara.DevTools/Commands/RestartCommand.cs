using Dara.DevTools.Parts;

namespace Dara.DevTools.Commands;

// restart <part>: stops the part and starts it alone, without its dependencies; restart api keeps the databases as
// they are, restart migrations runs them again (--reset --seed dev for new databases) with the api stopped meanwhile
public sealed class RestartCommand : DevCommand
{
    public RestartCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "restart";
    public override string Usage => "restart <part> [--reset] [--seed <name>] [--no-watch] [--window] [--timeout <s>]";
    public override string Summary => "Stop a part and start it alone, without its dependencies";
    public override IReadOnlyCollection<string> Switches => StartSwitches;

    public override async Task<int> RunAsync(CommandLine line)
    {
        var name = PartOf(line, "Restart which part?");
        if (name is null)
            return line.Interactive ? Done : throw new ArgumentException("restart needs a part");

        var entry = Supervisor.Entry(name);
        var part = Supervisor.Catalog.Find(entry?.Part ?? name, entry?.Details)
            ?? throw new InvalidOperationException($"no part {name}; the parts: {string.Join(", ", Supervisor.Catalog.Names)}");
        return await Supervisor.RestartAsync(part, OptionsOf(line, null)) ? Done : Failed;
    }
}
