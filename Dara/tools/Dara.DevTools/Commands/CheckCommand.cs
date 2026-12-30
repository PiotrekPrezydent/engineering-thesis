using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;

namespace Dara.DevTools.Commands;

// check [stack|parts]: the check of the environment alone, nothing starts; it names missing keys and files, never a
// value. Without parts the stack backend
public sealed class CheckCommand : DevCommand
{
    public CheckCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "check";
    public override string Usage => "check [stack|parts...] [--seed <name>|none]";
    public override string Summary => "Check the .env files, the SDK, Docker and the ports, start nothing";
    public override IReadOnlyCollection<string> Switches => ["--seed"];

    public override Task<int> RunAsync(CommandLine line)
    {
        var (parts, seed) = Resolve(line.Positional.Count == 0 ? ["backend"] : line.Positional);
        var order = DependencyPlan.Order(parts, Supervisor.Catalog.Get);
        var findings = Supervisor.Check(order, OptionsOf(line, seed));
        Context.Say($"check: {string.Join(", ", order.Select(p => p.Name))}");
        foreach (var finding in findings)
            Context.Say($"{(finding.Blocks ? "x" : "i")} {finding.Problem}: {finding.Fix}");

        var blocking = findings.Any(f => f.Blocks);
        Context.Say(blocking ? "check: something blocks the start" : "check: nothing blocks the start");
        return Task.FromResult(blocking ? Failed : Done);
    }
}
