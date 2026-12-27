using System.Collections.Concurrent;

namespace Dara.BuildingBlocks.UnitTests;

// shared state of the test handlers: failures to throw, gates to wait on, what ran and in which order
public class Probe
{
    private readonly ConcurrentDictionary<string, int> _failuresLeft = new();
    private readonly ConcurrentDictionary<string, int> _attempts = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _gates = new();
    private readonly ConcurrentDictionary<string, int> _runningInGroup = new();
    private readonly ConcurrentDictionary<string, int> _maxRunningInGroup = new();
    private readonly ConcurrentQueue<string> _started = new();
    private readonly ConcurrentQueue<string> _finished = new();

    // the error of a failed message cannot be stored
    public bool FailureRecordsLost { get; set; }

    public IReadOnlyList<string> Started => _started.ToList();
    public IReadOnlyList<string> Finished => _finished.ToList();

    public void FailFirst(string name, int times) => _failuresLeft[name] = times;

    public void Hold(string name) => _gates[name] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release(string name)
    {
        if (_gates.TryGetValue(name, out var gate))
            gate.TrySetResult();
    }

    public void ReleaseAll()
    {
        foreach (var gate in _gates.Values)
            gate.TrySetResult();
    }

    public int MaxRunningInGroup(string group) => _maxRunningInGroup.GetValueOrDefault(group);

    // throws while failures are left for the name, the message says which attempt failed
    public void ThrowIfFailing(string name)
    {
        var attempt = _attempts.AddOrUpdate(name, 1, (_, n) => n + 1);
        var left = _failuresLeft.GetValueOrDefault(name);
        if (left <= 0)
            return;

        _failuresLeft[name] = left - 1;
        throw new InvalidOperationException($"failure {attempt} of {name}");
    }

    public async Task RunAsync(string name, string? group, Func<Task> effect)
    {
        _started.Enqueue(name);
        if (group != null)
        {
            var running = _runningInGroup.AddOrUpdate(group, 1, (_, n) => n + 1);
            _maxRunningInGroup.AddOrUpdate(group, running, (_, max) => Math.Max(max, running));
        }

        try
        {
            if (_gates.TryGetValue(name, out var gate))
                await gate.Task;

            ThrowIfFailing(name);
            await effect();
            _finished.Enqueue(name);
        }
        finally
        {
            if (group != null)
                _runningInGroup.AddOrUpdate(group, 0, (_, n) => n - 1);
        }
    }
}
