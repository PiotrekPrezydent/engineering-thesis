using System.ComponentModel;
using System.Diagnostics;
using Dara.DevTools.Parts;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.Runtime;

// one running part: started here or adopted from state.json of an earlier call of the tool. The shell starts it
// through cmd (Background: hidden, the output redirected by cmd to the log file of the part, so the log does not depend
// on the tool; Window: a console of its own), so it inherits no handle of the tool and lives on after it. Stop closes
// the whole tree (cmd, dotnet watch, dotnet run and the app under it) and waits for the clean-up of the part
public sealed class PartProcess
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly Process _process;
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _exitHandled;

    private PartProcess(string name, Process process, DateTime startedAtUtc, LaunchMode mode, string? logFile)
    {
        Name = name;
        _process = process;
        ProcessId = process.Id;
        StartedAtUtc = startedAtUtc;
        Mode = mode;
        LogFile = logFile;
    }

    public string Name { get; }
    public int ProcessId { get; }
    public DateTime StartedAtUtc { get; }
    public LaunchMode Mode { get; }
    public string? LogFile { get; }
    public int? ExitCode { get; private set; }
    public bool IsRunning => !_ended.Task.IsCompleted;
    public Task Ended => _ended.Task;

    // raised once after the end, before Ended completes, on a thread of the pool (or in Watch)
    public event Action<PartProcess>? Exited;

    public static PartProcess Start(string name, PartLaunch launch, string? logFile)
    {
        var info = new ProcessStartInfo("cmd.exe", $"/d /s /c \"{CommandLineOf(name, launch, logFile)}\"")
        {
            UseShellExecute = true,
            WorkingDirectory = launch.WorkingDirectory,
            WindowStyle = launch.Mode == LaunchMode.Window ? ProcessWindowStyle.Normal : ProcessWindowStyle.Hidden
        };
        var process = Process.Start(info) ?? throw new InvalidOperationException($"{name} did not start");
        return new PartProcess(name, process, process.StartTime.ToUniversalTime(), launch.Mode, logFile);
    }

    // null when the process of the entry ended or its number belongs to another process now (numbers come back, the
    // start time does not)
    public static PartProcess? Adopt(RunStateEntry entry)
    {
        return entry.ProcessId is { } id && Find(id, entry.StartedAtUtc) is { } process
            ? new PartProcess(entry.Part, process, entry.StartedAtUtc, entry.Mode, entry.LogFile)
            : null;
    }

    // the process of the entry still runs
    public static bool IsAlive(RunStateEntry entry)
    {
        using var process = Adopt(entry)?._process;
        return process is not null;
    }

    // follows the process to its end; after the handlers of Exited are there and the entry is in the state, because a
    // process that has ended by then raises Exited at once
    public void Watch()
    {
        try
        {
            _process.EnableRaisingEvents = true;
            _process.Exited += (_, _) => OnExited();
            if (_process.HasExited)
                OnExited();
        }
        catch (InvalidOperationException)
        {
            OnExited();
        }
        catch (Win32Exception)
        {
            // it runs, but gives this call no full access (another call started it as administrator)
            _ = PollAsync();
        }
    }

    // the line cmd runs: the variables of the part, its program and the redirection to the log
    public static string CommandLineOf(string name, PartLaunch launch, string? logFile)
    {
        var steps = new List<string>();
        if (launch.Mode == LaunchMode.Window)
            steps.Add($"title Dara {Plain(name)}");

        foreach (var (key, value) in launch.Environment)
            steps.Add($"set \"{Plain(key)}={Plain(value)}\"");

        var command = string.Join(" ", new[] { launch.FileName }.Concat(launch.Arguments).Select(Quote));
        if (logFile is not null)
            command += $" > {Quote(logFile)} 2>&1";

        steps.Add(command);
        return string.Join(" && ", steps);
    }

    // inside quotes cmd takes & | < > ^ and spaces as they are
    public static string Quote(string argument)
    {
        Plain(argument);
        return argument.Length > 0 && argument.All(c => char.IsAsciiLetterOrDigit(c) || "-_./:\\=,@+".Contains(c))
            ? argument
            : $"\"{argument}\"";
    }

    // false when the process did not end in time
    public async Task<bool> StopAsync()
    {
        if (!IsRunning)
            return true;

        // taskkill finds the tree before it ends the root; Kill(entireProcessTree) of a process adopted from state.json
        // ends the root only (it looks for children by the start time of a root that has ended by then)
        try
        {
            var info = new ProcessStartInfo("taskkill", $"/PID {ProcessId} /T /F")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var taskkill = Process.Start(info)!;
            await taskkill.WaitForExitAsync().WaitAsync(StopTimeout);
        }
        catch (Exception e) when (e is Win32Exception or TimeoutException)
        {
        }

        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or AggregateException)
        {
            // it ended in the meantime, or the wait below runs out
        }

        try
        {
            await _ended.Task.WaitAsync(StopTimeout);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    public string Describe()
    {
        return IsRunning
            ? $"running, pid {ProcessId}, since {StartedAtUtc.ToLocalTime():HH:mm:ss}"
            : $"exited ({(ExitCode is { } code ? code.ToString() : "?")})";
    }

    // cmd cannot keep a quote or a percent sign in a quoted argument
    private static string Plain(string text)
    {
        if (text.Contains('"') || text.Contains('%'))
            throw new InvalidOperationException("an argument, a path or a variable with \" or % cannot go through cmd");

        return text;
    }

    // null when the process has ended or its number belongs to another one
    private static Process? Find(int id, DateTime startedAtUtc)
    {
        Process? process = null;
        try
        {
            process = Process.GetProcessById(id);
            if (Math.Abs((process.StartTime.ToUniversalTime() - startedAtUtc).TotalSeconds) <= 1)
                return process;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
        }

        process?.Dispose();
        return null;
    }

    private async Task PollAsync()
    {
        while (Find(ProcessId, StartedAtUtc) is { } process)
        {
            process.Dispose();
            await Task.Delay(PollInterval);
        }

        OnExited();
    }

    private void OnExited()
    {
        if (Interlocked.Exchange(ref _exitHandled, 1) != 0)
            return;

        try
        {
            ExitCode = _process.ExitCode;
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            ExitCode = null;
        }

        try
        {
            Exited?.Invoke(this);
        }
        finally
        {
            _process.Dispose();
            _ended.TrySetResult();
        }
    }
}
