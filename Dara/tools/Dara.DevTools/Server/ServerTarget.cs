using System.Diagnostics;
using Dara.DevTools.Interaction;
using Dara.DevTools.Processes;

namespace Dara.DevTools.Server;

// the api under dotnet watch with the http profile and the default seed (--seed Dara/seeds/default, like run-api.ps1):
// a change hot reloads, a change hot reload cannot apply restarts the app by itself and the seed runs again. The checks
// of EnvironmentCheck run first; what blocks is printed with its fix
public sealed class ServerTarget : IDevTarget
{
    private readonly DevPaths _paths;
    private readonly Prompt _prompt;

    public ServerTarget(DevPaths paths, Prompt prompt)
    {
        _paths = paths;
        _prompt = prompt;
    }

    public string Name => "server";

    public async Task<ProcessStartInfo?> PrepareAsync()
    {
        if (!await CheckAsync())
            return null;

        // a process started by the shell gets the environment of the tool
        Environment.SetEnvironmentVariable("DOTNET_WATCH_RESTART_ON_RUDE_EDIT", "true");
        Environment.SetEnvironmentVariable("DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER", "1");

        var info = new ProcessStartInfo("dotnet") { UseShellExecute = true, WorkingDirectory = _paths.ApiProject };
        foreach (var argument in new[] { "watch", "run", "--project", _paths.ApiProject, "--launch-profile", "http", "--", "--seed", _paths.DefaultSeedFolder })
            info.ArgumentList.Add(argument);

        _prompt.Say($"panel: {DevPaths.ServerUrl} (seed Dara/seeds/default: login bob or room-101, password: Seed__UserPassword in Dara/src/Api/Dara.Api/.env)");
        _prompt.Say("the data lives in memory: after a restart of the server reload the clients (reload-clients)");
        return info;
    }

    public void CleanUp()
    {
    }

    // true when nothing blocks; offers the setup script once when only .env is the problem
    private async Task<bool> CheckAsync()
    {
        var findings = EnvironmentCheck.Run(_paths, withSeed: true);
        Print(findings);
        if (!findings.Any(f => f.Blocks))
            return true;

        if (findings.Where(f => f.Blocks).All(f => f.Fix == EnvironmentCheck.SetupFix)
            && _prompt.TryChoose<string>("The server cannot start yet", ["run setup-dev.ps1 now"], s => s, out _))
        {
            await ConsoleCommand.RunAsync("powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", _paths.SetupScript);
            findings = EnvironmentCheck.Run(_paths, withSeed: true);
            Print(findings);
            return !findings.Any(f => f.Blocks);
        }

        return false;
    }

    private void Print(IReadOnlyList<Finding> findings)
    {
        foreach (var finding in findings)
            _prompt.Say($"{(finding.Blocks ? "x" : "i")} {finding.Problem}: {finding.Fix}");
    }
}
