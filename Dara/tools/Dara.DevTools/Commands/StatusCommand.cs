using System.Text.Json;
using Dara.DevTools.Interaction;
using Dara.DevTools.Parts;

namespace Dara.DevTools.Commands;

// status [--json]: the parts the tool started and the servers that answer without it, with their state now (/health of
// the api); --json for scripts and agents
public sealed class StatusCommand : DevCommand
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public StatusCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "status";
    public override string Usage => "status [--json]";
    public override string Summary => "The parts, their state, process, address and log";
    public override IReadOnlyCollection<string> Switches => ["--json"];

    public override async Task<int> RunAsync(CommandLine line)
    {
        var rows = await StatusTable.RowsAsync(Context);
        if (line.Has("--json"))
            Context.Prompt.Say(JsonSerializer.Serialize(new { seed = Supervisor.Seed, parts = rows }, Json));
        else
            StatusTable.Print(rows, Supervisor.Seed, Context.Prompt);

        return Done;
    }
}
