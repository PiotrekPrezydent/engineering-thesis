namespace Dara.DevTools.Processes;

// every process the tool started: one running process per name, a line when one exits, and everything stopped when
// the tool ends
public sealed class ProcessBoard
{
    private readonly object _lock = new();
    private readonly List<DevProcess> _processes = [];
    private readonly TextWriter _output;

    public ProcessBoard(TextWriter output)
    {
        _output = output;
    }

    public IReadOnlyList<DevProcess> All
    {
        get
        {
            lock (_lock)
                return _processes.ToList();
        }
    }

    public IReadOnlyList<DevProcess> Running => All.Where(p => p.IsRunning).ToList();

    public async Task<DevProcess?> StartAsync(IDevTarget target)
    {
        if (All.Any(p => p.IsRunning && p.Name == target.Name))
        {
            _output.WriteLine($"{target.Name} is running already");
            return null;
        }

        var process = new DevProcess(target);
        process.Exited += p => _output.WriteLine($"{Environment.NewLine}[devtools] {p.Describe()}");
        if (!await process.StartAsync())
            return null;

        lock (_lock)
        {
            _processes.RemoveAll(p => p.Name == target.Name && !p.IsRunning);
            _processes.Add(process);
        }

        _output.WriteLine($"started {process.Describe()}");
        return process;
    }

    public async Task StopAllAsync(Func<DevProcess, bool>? filter = null)
    {
        var stopping = Running.Where(p => filter is null || filter(p)).Select(p => p.StopAsync());
        await Task.WhenAll(stopping);
    }

    public void ClearExited()
    {
        lock (_lock)
            _processes.RemoveAll(p => !p.IsRunning);
    }
}
