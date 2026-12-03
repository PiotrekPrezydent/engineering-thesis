using System.Diagnostics;

namespace Dara.DevTools.Processes;

// one target running in its own console window: the shell starts it (UseShellExecute), so its output stays in that
// window and the tool sees only the state and the exit code. Stop closes the whole tree (dotnet watch and dotnet run
// start the app as a child) and waits for the clean-up of the target
public sealed class DevProcess
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);

    private readonly object _lock = new();
    private Process? _process;
    private TaskCompletionSource? _ended;

    public DevProcess(IDevTarget target)
    {
        Target = target;
    }

    public IDevTarget Target { get; }
    public string Name => Target.Name;
    public int? ProcessId { get; private set; }
    public DateTime? StartedAt { get; private set; }
    public int? ExitCode { get; private set; }
    public bool IsRunning => _ended is { Task.IsCompleted: false };

    // raised after the clean-up of the target, on a thread of the pool
    public event Action<DevProcess>? Exited;

    public async Task<bool> StartAsync()
    {
        if (IsRunning)
            return false;

        var info = await Target.PrepareAsync();
        if (info is null)
            return false;

        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => OnExited(process, ended);
        lock (_lock)
        {
            process.Start();
            _process = process;
            _ended = ended;
            ProcessId = process.Id;
            StartedAt = DateTime.Now;
            ExitCode = null;
        }

        return true;
    }

    public async Task StopAsync()
    {
        Process? process;
        Task? ended;
        lock (_lock)
        {
            process = _process;
            ended = _ended?.Task;
        }

        if (process is null || ended is null || ended.IsCompleted)
            return;

        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // it ended on its own in the meantime
        }

        await ended.WaitAsync(StopTimeout);
    }

    public async Task<bool> RestartAsync()
    {
        await StopAsync();
        return await StartAsync();
    }

    public string Describe()
    {
        var state = IsRunning
            ? $"running, pid {ProcessId}, since {StartedAt:HH:mm:ss}"
            : StartedAt is null ? "not started" : $"exited ({ExitCode})";
        return $"{Name}: {state}";
    }

    private void OnExited(Process process, TaskCompletionSource ended)
    {
        try
        {
            ExitCode = process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            ExitCode = null;
        }

        try
        {
            Target.CleanUp();
        }
        finally
        {
            process.Dispose();
            ended.TrySetResult();
            Exited?.Invoke(this);
        }
    }
}
