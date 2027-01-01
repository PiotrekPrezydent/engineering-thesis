using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Dara.DevTools.Runtime;

// ends a process with everything it started and waits for all of it. A process goes first and its children are listed
// after its end: a list made before (taskkill /T) misses a child started in the meantime, and that one would run on
internal static class ProcessTree
{
    private const uint SnapshotOfProcesses = 0x2;

    // the console window of the tree: it ends by itself after its last program. Without it a program that is just
    // starting fails, and Windows shows the user an error window about it (0xc0000142)
    private const string ConsoleHost = "conhost.exe";

    private static readonly IntPtr InvalidHandle = new(-1);

    // false when one of them could not be ended or did not end in time
    public static async Task<bool> EndAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            // the open handle keeps the number of the process from a new process until its children are found
            _ = process.SafeHandle;
            var startedAt = process.StartTime;
            Kill(process);
            await process.WaitForExitAsync(cancellationToken);

            var ended = true;
            foreach (var child in ChildrenOf(process.Id, startedAt))
            {
                using (child)
                    ended &= await EndAsync(child, cancellationToken);
            }

            return ended;
        }
        catch (InvalidOperationException)
        {
            // it ended by itself
            return true;
        }
        catch (Exception e) when (e is Win32Exception or OperationCanceledException)
        {
            return false;
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (Win32Exception)
        {
            // Windows refuses it for a process that is ending already; the wait tells
        }
    }

    // a process keeps the number of its parent after the end of the parent, so an older process with that number is not
    // a child
    private static List<Process> ChildrenOf(int id, DateTime startedAt)
    {
        var children = new List<Process>();
        foreach (var childId in IdsOfChildren(id))
        {
            Process? child = null;
            try
            {
                child = Process.GetProcessById(childId);
                if (child.StartTime >= startedAt)
                {
                    children.Add(child);
                    continue;
                }
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
            {
                // it has ended, or it belongs to the system
            }

            child?.Dispose();
        }

        return children;
    }

    private static List<int> IdsOfChildren(int id)
    {
        var snapshot = CreateToolhelp32Snapshot(SnapshotOfProcesses, 0);
        if (snapshot == InvalidHandle)
            throw new Win32Exception(Marshal.GetLastPInvokeError());

        try
        {
            var ids = new List<int>();
            var entry = new ProcessEntry { Size = Marshal.SizeOf<ProcessEntry>() };
            for (var found = Process32First(snapshot, ref entry); found; found = Process32Next(snapshot, ref entry))
            {
                if (entry.ParentProcessId == id && !ConsoleHost.Equals(entry.FileName, StringComparison.OrdinalIgnoreCase))
                    ids.Add(entry.ProcessId);
            }

            return ids;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    // PROCESSENTRY32W
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public int Size;
        public uint Usage;
        public int ProcessId;
        public UIntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public int ParentProcessId;
        public int BasePriority;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string FileName;
    }
}
