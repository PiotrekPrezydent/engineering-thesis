using System.ComponentModel;
using System.Diagnostics;

namespace Dara.Plugins.Apps.State;

// the processes this plugin started, by alias without regard to case; a new instance of the plugin class serves each
// call, so the list is static. It holds the Process objects themselves, so a reused PID is never taken for ours;
// exited ones are pruned and disposed on every read, but never one that a call is closing right now
internal static class StartedProcesses
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, List<Entry>> ByAlias = new(StringComparer.OrdinalIgnoreCase);

    // starts the command unless maxRunning processes already run; null when the system gave no process to follow
    public static Process? Start(string alias, string command, int maxRunning)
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

            if (process is null)
                return null;

            if (!ByAlias.TryGetValue(alias, out var entries))
                ByAlias[alias] = entries = [];

            entries.Add(new Entry(process));
            return process;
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

    // the running processes of the alias for the caller to close; they stay on the list and count as running until
    // EndClose, and a second call at the same time does not get them
    public static IReadOnlyList<Process> BeginClose(string alias)
    {
        lock (Gate)
        {
            Prune();
            if (!ByAlias.TryGetValue(alias, out var entries))
                return [];

            var closing = entries.Where(entry => !entry.Closing).ToList();
            closing.ForEach(entry => entry.Closing = true);
            return closing.Select(entry => entry.Process).ToList();
        }
    }

    // a process that ended leaves the list; one that did not is a running one again
    public static void EndClose(string alias, Process process, bool ended)
    {
        lock (Gate)
        {
            var entries = ByAlias[alias];
            var entry = entries.Single(item => ReferenceEquals(item.Process, process));
            entry.Closing = false;
            if (!ended)
                return;

            process.Dispose();
            entries.Remove(entry);
            if (entries.Count == 0)
                ByAlias.Remove(alias);
        }
    }

    private static void Prune()
    {
        foreach (var (alias, entries) in ByAlias.ToList())
        {
            entries.RemoveAll(entry =>
            {
                if (entry.Closing || !HasExited(entry.Process))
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
        catch (Win32Exception)
        {
            // no access to its state, for example an elevated one: taken for running
            return false;
        }
    }

    private sealed class Entry(Process process)
    {
        public Process Process { get; } = process;

        public bool Closing { get; set; }
    }
}
