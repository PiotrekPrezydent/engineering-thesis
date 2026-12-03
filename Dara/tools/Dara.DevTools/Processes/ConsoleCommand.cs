using System.Diagnostics;

namespace Dara.DevTools.Processes;

// a short command in the console of the tool (a build, a setup script): its output goes here and the tool waits
public static class ConsoleCommand
{
    public static async Task<bool> RunAsync(string fileName, params string[] arguments)
    {
        var info = new ProcessStartInfo(fileName) { UseShellExecute = false };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        using var process = Process.Start(info)!;
        await process.WaitForExitAsync();
        return process.ExitCode == 0;
    }

    public static Task<bool> BuildAsync(string project)
    {
        return RunAsync("dotnet", "build", project, "--nologo", "-v", "q");
    }
}
