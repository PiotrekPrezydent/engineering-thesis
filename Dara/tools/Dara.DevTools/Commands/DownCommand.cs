using Dara.DevTools.Parts;

namespace Dara.DevTools.Commands;

// down [parts]: stops the named parts or everything in the state, the parts that depend on others first; SQL Server
// stops with docker compose stop (the data stays in its volume), a console client gets its folder removed
public sealed class DownCommand : DevCommand
{
    public DownCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "down";
    public override string Usage => "down [parts...]";
    public override string Summary => "Stop parts, everything the tool started without names";

    public override async Task<int> RunAsync(CommandLine line)
    {
        if (Supervisor.Entries.Count == 0)
        {
            Context.Say("down: nothing started by the tool");
            return Done;
        }

        if (!await Supervisor.DownAsync(line.Positional.Count == 0 ? null : line.Positional.ToList()))
            return Failed;

        Context.Say("down: done");
        return Done;
    }
}
