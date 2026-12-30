using System.ComponentModel;
using System.Diagnostics;

namespace Dara.Database.IntegrationTests.SqlServer;

// the command line tool of SQL Server LocalDB
public static class LocalDbCommand
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    public static async Task<bool> IsInstalledAsync()
    {
        try
        {
            await RunAsync("info");
            return true;
        }
        catch (Win32Exception)
        {
            // no such program
            return false;
        }
    }

    public static async Task<(int ExitCode, string Output)> RunAsync(params string[] arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("sqllocaldb", arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };
        process.Start();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();

        using var timeoutCts = new CancellationTokenSource(Timeout);
        await process.WaitForExitAsync(timeoutCts.Token);

        return (process.ExitCode, $"{await output}{await error}".Trim());
    }
}
