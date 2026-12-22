using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Dara.Plugins.Apps.State;

namespace Dara.Plugins.Apps.Functions;

// sample plugin: starting and closing applications from the list of the owner of the device. The model gives an alias,
// never a path or arguments; the list (allowedApps) and the most processes at once (maxRunning) are hidden settings
public class Apps
{
    private const string NoneAllowed = "no applications are allowed on this device";

    public string ListApps(string allowedApps = "")
    {
        var allowed = Parse(allowedApps);
        var result = allowed.Count == 0 ? NoneAllowed : string.Join("\n", allowed.Keys);
        Console.WriteLine(result);
        return result;
    }

    public string StartApp([StringLength(40)] string app, string allowedApps = "", int maxRunning = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRunning, 1);
        var (alias, command) = Resolve(app, allowedApps);
        var process = StartedProcesses.Start(alias, command, maxRunning);
        if (process is null)
        {
            Console.WriteLine($"{alias} started, cannot be followed");
            return $"started {alias}, but it cannot be followed, so StopApp and IsRunning do not see it";
        }

        Console.WriteLine($"{alias} started (PID {process.Id})");
        return $"started {alias} (PID {process.Id})";
    }

    // false when nothing was running or a process could not be closed; such a process stays on the list of the running ones
    public bool StopApp([StringLength(40)] string app, string allowedApps = "")
    {
        var (alias, _) = Resolve(app, allowedApps);
        var processes = StartedProcesses.BeginClose(alias);
        if (processes.Count == 0)
        {
            Console.WriteLine($"{alias} does not run");
            return false;
        }

        var allEnded = true;
        foreach (var process in processes)
        {
            var ended = false;
            try
            {
                ended = Close(alias, process);
            }
            finally
            {
                StartedProcesses.EndClose(alias, process, ended);
            }

            allEnded &= ended;
        }

        return allEnded;
    }

    public bool IsRunning([StringLength(40)] string app, string allowedApps = "")
    {
        var (alias, _) = Resolve(app, allowedApps);
        var running = StartedProcesses.IsRunning(alias);
        Console.WriteLine($"{alias} {(running ? "runs" : "does not run")}");
        return running;
    }

    // whether the process ended
    private static bool Close(string alias, Process process)
    {
        var pid = process.Id;
        try
        {
            if (process.CloseMainWindow() && process.WaitForExit(TimeSpan.FromSeconds(5)))
            {
                Console.WriteLine($"{alias} closed (PID {pid})");
                return true;
            }

            process.Kill(entireProcessTree: false);
            var ended = process.WaitForExit(TimeSpan.FromSeconds(5));
            Console.WriteLine($"{alias} {(ended ? "killed" : "did not end after the kill")} (PID {pid})");
            return ended;
        }
        catch (InvalidOperationException)
        {
            Console.WriteLine($"{alias} already ended (PID {pid})");
            return true;
        }
        catch (Win32Exception)
        {
            Console.WriteLine($"{alias} could not be closed (PID {pid})");
            return false;
        }
    }

    private static (string Alias, string Command) Resolve(string app, string allowedApps)
    {
        var allowed = Parse(allowedApps);
        if (allowed.Count == 0)
            throw new InvalidOperationException(NoneAllowed);

        var name = app.Trim();
        foreach (var (alias, command) in allowed)
        {
            if (string.Equals(alias, name, StringComparison.OrdinalIgnoreCase))
                return (alias, command);
        }

        throw new ArgumentException($"unknown application {name}, allowed: {string.Join(", ", allowed.Keys)}", nameof(app));
    }

    // "alias=command;alias2=command2": pairs split on ; and the first =, trimmed, empty pairs skipped
    private static Dictionary<string, string> Parse(string allowedApps)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in allowedApps.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var at = pair.IndexOf('=');
            var alias = at < 0 ? "" : pair[..at].Trim();
            var command = at < 0 ? "" : pair[(at + 1)..].Trim();
            if (alias.Length == 0 || command.Length == 0)
                throw new ArgumentException("the list of applications has a pair without alias or command", nameof(allowedApps));

            if (!result.TryAdd(alias, command))
                throw new ArgumentException($"the list of applications repeats the alias {alias}", nameof(allowedApps));
        }

        return result;
    }
}
