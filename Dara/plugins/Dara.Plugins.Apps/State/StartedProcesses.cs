using System.ComponentModel;
using System.Diagnostics;

namespace Dara.Plugins.Apps.State;

// the processes this plugin started, by alias without regard to case; a new instance of the plugin class serves each
// call, so the list is static. It holds the Process objects themselves, so a reused PID is never taken for ours;
// exited ones are pruned and disposed on every read
internal static class StartedProcesses
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, List<Entry>> ByAlias = new(StringComparer.OrdinalIgnoreCase);

    // starts the command unless maxRunning processes already run; null when the system gave no process to follow
    public static (Process? Process, DateTimeOffset StartedAt) Start(string alias, string command, int maxRunning)
    {
        lock (Gate)
        {
            Prune();
            var running = ByAlias.Values.Sum(list => list.Count);
            if (running >= maxRunning)
                throw new InvalidOperationException($"{running} applications already run, the most this device allows");

            // the message of the system names the working folder, so the model gets a short one without the command
            Process? process;
            try
            {
                process = Process.Start(new ProcessStartInfo(command) { UseShellExecute = true });
            }
            catch (Win32Exception)
            {
                throw new InvalidOperationException($"{alias} could not be started, check its command on this device");
            }
            var startedAt = DateTimeOffset.Now;
            if (process is null)
                return (null, startedAt);

            if (!ByAlias.TryGetValue(alias, out var entries))
                ByAlias[alias] = entries = [];

            entries.Add(new Entry(process, startedAt));
            return (process, startedAt);
        }
    }

    public static bool IsRunning(string alias)
    {
        lock (Gate)
        {
            Prune();
            return ByAlias.ContainsKey(alias);
        }
    }

    // hands the running processes of the alias over to the caller, who closes and disposes them
    public static IReadOnlyList<Process> Take(string alias)
    {
        lock (Gate)
        {
            Prune();
            if (!ByAlias.Remove(alias, out var entries))
                return [];

            return entries.Select(entry => entry.Process).ToList();
        }
    }

    private static void Prune()
    {
        foreach (var (alias, entries) in ByAlias.ToList())
        {
            entries.RemoveAll(entry =>
            {
                if (!HasExited(entry.Process))
                    return false;

                entry.Process.Dispose();
                return true;
            });

            if (entries.Count == 0)
                ByAlias.Remove(alias);
        }
    }

    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private sealed record Entry(Process Process, DateTimeOffset StartedAt);
}
