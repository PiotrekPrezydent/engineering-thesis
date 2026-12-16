using Dara.DevTools.Parts;

namespace Dara.DevTools.Commands;

// setup: Dara/scripts/setup-dev.ps1, the one writer of the three .env files (it creates them from their templates and
// never changes a value that is set), then the check of the stack backend again
public sealed class SetupCommand : DevCommand
{
    public SetupCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "setup";
    public override string Usage => "setup";
    public override string Summary => "Create or complete the three .env files (setup-dev.ps1), then check";

    public override async Task<int> RunAsync(CommandLine line)
    {
        if (!await RunScriptAsync(Context))
            return Failed;

        return await new CheckCommand(Context).RunAsync(CommandLine.Parse(["check"]));
    }

    public static async Task<bool> RunScriptAsync(PartContext context)
    {
        context.Say($"setup: {context.Paths.Show(context.Paths.SetupScript)}");
        var done = await context.Shell.RunAsync("powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", context.Paths.SetupScript);
        context.ReloadEnv();
        return done;
    }
}
