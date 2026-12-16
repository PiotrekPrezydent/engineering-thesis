using Dara.DevTools.Environment;
using Dara.DevTools.Parts;
using Dara.DevTools.Stacks;

namespace Dara.DevTools.Commands;

// up [stack|parts] [--reset] [--seed <name>] [--no-watch] [--window] [--timeout <s>]: the check of the environment,
// the plan and the start in its order with waiting for readiness; it ends when everything is ready and the parts keep
// running. Without parts the stack backend (the menu asks)
public sealed class UpCommand : DevCommand
{
    public UpCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "up";
    public override string Usage => "up [stack|parts...] [--reset] [--seed <name>|none] [--no-watch] [--window] [--timeout <s>]";
    public override string Summary => "Start a stack or parts with what they need, each ready before the next";
    public override IReadOnlyCollection<string> Switches => StartSwitches;

    public override async Task<int> RunAsync(CommandLine line)
    {
        var names = line.Positional.ToList();
        if (names.Count == 0)
        {
            if (line.Interactive)
            {
                if (!Context.Prompt.TryChoose("Stack", StackCatalog.All, s => $"{s.Name}: {s.Description}", out var stack))
                    return Done;
                names.Add(stack.Name);
            }
            else
            {
                names.Add("backend");
            }
        }

        var (parts, seed) = Resolve(names);
        var options = OptionsOf(line, seed);
        if (line.Interactive && !await OfferSetupAsync(parts, options))
            return Failed;

        if (!await Supervisor.UpAsync(parts, options, withDependencies: true))
            return Failed;

        Context.Say("up: ready; status shows the parts, logs <part> their output, down stops them");
        return Done;
    }

    // the menu runs setup-dev.ps1 once when only the .env files block
    private async Task<bool> OfferSetupAsync(IReadOnlyList<IPart> parts, Runtime.LaunchOptions options)
    {
        var order = Runtime.DependencyPlan.Order(parts, Supervisor.Catalog.Get);
        var blocking = Supervisor.Check(order, options).Where(f => f.Blocks).ToList();
        if (blocking.Count == 0 || blocking.Any(f => f.Fix != EnvironmentCheck.SetupFix))
            return true;

        foreach (var finding in blocking)
            Context.Say($"x {finding.Problem}");

        if (!Context.Prompt.TryChoose<string>("The .env files are not ready", ["run setup now"], s => s, out _))
            return false;

        return await SetupCommand.RunScriptAsync(Context);
    }
}
