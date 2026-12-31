using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Dara.Plugins.SystemMonitor.Values;

namespace Dara.Plugins.SystemMonitor.Functions;

// sample plugin: read only state of the device (memory, drives, uptime, processes). Nothing is started, stopped or
// changed, and no machine name, user name, command line or path is shown
public class SystemMonitor
{
    private const double Gb = 1024.0 * 1024 * 1024;
    private const double Mb = 1024.0 * 1024;

    public string GetSnapshot(string drives = "")
    {
        var lines = new List<string>
        {
            $"os: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})",
            $"processors: {Environment.ProcessorCount}",
            $"memory: {MemoryLine()}",
            $"uptime: {UptimeLine(TimeSpan.FromMilliseconds(Environment.TickCount64))}"
        };
        lines.AddRange(DriveLines(drives));
        return Show(lines);
    }

    public string GetTopProcesses([Range(1, 50)] int count = 10, ProcessOrder orderBy = ProcessOrder.Memory,
        bool showProcessNames = true, int maxProcesses = 15)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxProcesses, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var shown = Math.Min(count, maxProcesses);

        var rows = new List<Row>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    rows.Add(new Row(process.Id, process.ProcessName, process.WorkingSet64, process.TotalProcessorTime));
                }
                catch (Exception ex) when (IsUnreadable(ex))
                {
                    // no access to this process, skipped
                }
            }
        }

        var ordered = orderBy == ProcessOrder.CpuTime
            ? rows.OrderByDescending(r => r.Cpu).ThenBy(r => r.Pid)
            : rows.OrderByDescending(r => r.Memory).ThenBy(r => r.Pid);

        var lines = new List<string>();
        if (shown < count)
            lines.Add($"{shown} processes shown, the most this device lists ({count} asked)");
        lines.Add("PID | name | memory MB | CPU time");
        foreach (var row in ordered.Take(shown))
        {
            var name = showProcessNames ? row.Name : "-";
            lines.Add($"{row.Pid} | {name} | {(row.Memory / Mb).ToString("F0", CultureInfo.InvariantCulture)} | {Format(row.Cpu)}");
        }

        return Show(lines);
    }

    public string FindProcess([StringLength(60, MinimumLength = 2)] string name)
    {
        var wanted = name.Trim();
        if (wanted.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            wanted = wanted[..^4];
        if (wanted.Length == 0)
            throw new ArgumentException("the name of the process is empty", nameof(name));

        var count = 0;
        long memory = 0;
        DateTime? oldest = null;
        foreach (var process in Process.GetProcessesByName(wanted))
        {
            using (process)
            {
                count++;
                try
                {
                    memory += process.WorkingSet64;
                }
                catch (Exception ex) when (IsUnreadable(ex))
                {
                    // no access to this process, its memory is not counted
                }

                try
                {
                    var started = process.StartTime;
                    if (oldest is null || started < oldest)
                        oldest = started;
                }
                catch (Exception ex) when (IsUnreadable(ex))
                {
                    // start time unknown when access is denied
                }
            }
        }

        // the asked name is the only name ever shown
        string result;
        if (count == 0)
        {
            result = $"no process {wanted} runs";
        }
        else
        {
            var start = oldest is null ? "start time unknown" : $"oldest started {oldest.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}";
            result = $"{wanted} runs: {count} {(count == 1 ? "process" : "processes")}, {(memory / Mb).ToString("F0", CultureInfo.InvariantCulture)} MB, {start}";
        }

        return Show([result]);
    }

    // a process of another account, or one that ended after it was listed
    private static bool IsUnreadable(Exception exception) => exception is Win32Exception or InvalidOperationException or NotSupportedException;

    private static string MemoryLine()
    {
        // the runtime reads the memory of the device only during a collection, so a cheap one comes before each reading
        GC.Collect(0);
        var info = GC.GetGCMemoryInfo();
        var total = info.TotalAvailableMemoryBytes;
        var used = info.MemoryLoadBytes;
        var percent = total > 0 ? used * 100.0 / total : 0;
        return $"{(used / Gb).ToString("F1", CultureInfo.InvariantCulture)} of {(total / Gb).ToString("F1", CultureInfo.InvariantCulture)} GB in use ({percent.ToString("F0", CultureInfo.InvariantCulture)}%)";
    }

    private static string UptimeLine(TimeSpan up) =>
        $"{(int)up.TotalDays} d {up.Hours} h {up.Minutes} min";

    private static List<string> DriveLines(string drives)
    {
        var lines = new List<string>();
        var all = DriveInfo.GetDrives();
        var asked = drives.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        if (asked.Length == 0)
        {
            foreach (var drive in all.Where(d => d.DriveType == DriveType.Fixed))
                AddDrive(lines, drive);
            return lines;
        }

        foreach (var item in asked)
        {
            var key = item.TrimEnd('\\', '/');
            var drive = all.FirstOrDefault(d => string.Equals(d.Name.TrimEnd('\\', '/'), key, StringComparison.OrdinalIgnoreCase));
            if (drive is null)
                lines.Add($"{key}\\ not ready");
            else
                AddDrive(lines, drive);
        }

        return lines;
    }

    private static void AddDrive(List<string> lines, DriveInfo drive)
    {
        try
        {
            if (!drive.IsReady)
            {
                lines.Add($"{drive.Name} not ready");
                return;
            }

            lines.Add($"drive {drive.Name}: {(drive.AvailableFreeSpace / Gb).ToString("F1", CultureInfo.InvariantCulture)} GB free of {(drive.TotalSize / Gb).ToString("F1", CultureInfo.InvariantCulture)} GB");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lines.Add($"{drive.Name} not ready");
        }
    }

    private static string Format(TimeSpan time) =>
        $"{(int)time.TotalHours:D2}:{time.Minutes:D2}:{time.Seconds:D2}";

    private static string Show(List<string> lines)
    {
        var text = string.Join('\n', lines);
        Console.WriteLine(text);
        return text;
    }

    private sealed record Row(int Pid, string Name, long Memory, TimeSpan Cpu);
}
