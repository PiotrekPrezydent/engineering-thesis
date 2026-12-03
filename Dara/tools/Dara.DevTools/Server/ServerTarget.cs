using System.Diagnostics;
using Dara.DevTools.Interaction;
using Dara.DevTools.Processes;

namespace Dara.DevTools.Server;

// the api under dotnet watch with the http profile, like run-api.ps1: SQL Server in Docker and Dara.MigrationService (the
// migrations, the development data on empty databases) first; a change hot reloads, a change hot reload cannot apply
// restarts the app by itself and the data stays in SQL Server. The checks of EnvironmentCheck run first; what blocks is
// printed with its fix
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
        if (!await CheckAsync() || !await PrepareDatabaseAsync())
            return null;

        // a process started by the shell gets the environment of the tool
        Environment.SetEnvironmentVariable("DOTNET_WATCH_RESTART_ON_RUDE_EDIT", "true");
        Environment.SetEnvironmentVariable("DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER", "1");

        var info = new ProcessStartInfo("dotnet") { UseShellExecute = true, WorkingDirectory = _paths.ApiProject };
        foreach (var argument in new[] { "watch", "run", "--project", _paths.ApiProject, "--launch-profile", "http" })
            info.ArgumentList.Add(argument);

        _prompt.Say($"panel: {DevPaths.ServerUrl} (login bob, room-101, alice, carol or dave, password: Seed__UserPassword in Dara/src/Api/Dara.Api/.env)");
        _prompt.Say("the data lives in SQL Server (Docker): a restart of the server keeps it, Dara/scripts/run-api.ps1 -Reset starts from new data");
        return info;
    }

    // SQL Server up (docker compose waits for its healthcheck), then the migrations and the seed of empty databases
    private async Task<bool> PrepareDatabaseAsync()
    {
        _prompt.Say("SQL Server: docker compose up (Dara/docker-compose.yml)");
        if (!await ConsoleCommand.RunAsync("docker", "compose", "--project-directory", _paths.Root, "-f", _paths.ComposeFile, "--env-file", _paths.EnvFile,
                "up", "-d", "--wait"))
        {
            _prompt.Say("x SQL Server did not start: is Docker Desktop running?");
            return false;
        }

        if (!await ConsoleCommand.RunAsync("dotnet", "run", "--project", _paths.MigrationServiceProject))
        {
            _prompt.Say("x Dara.MigrationService failed (its output is above), the server does not start");
            return false;
        }

        return true;
    }

    public void CleanUp()
    {
    }

    // true when nothing blocks; offers the setup script once when only .env is the problem
    private async Task<bool> CheckAsync()
    {
        var findings = EnvironmentCheck.Run(_paths);
        Print(findings);
        if (!findings.Any(f => f.Blocks))
            return true;

        if (findings.Where(f => f.Blocks).All(f => f.Fix == EnvironmentCheck.SetupFix)
            && _prompt.TryChoose<string>("The server cannot start yet", ["run setup-dev.ps1 now"], s => s, out _))
        {
            await ConsoleCommand.RunAsync("powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", _paths.SetupScript);
            findings = EnvironmentCheck.Run(_paths);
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
