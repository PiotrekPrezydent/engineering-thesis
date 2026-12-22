using Microsoft.Extensions.Time.Testing;

namespace Dara.Testing;

// a stopped clock for a worker that checks something and then sleeps for the check interval. An advance returns after the
// worker checked with the new time and sleeps again, so a test also sees that a check changed nothing.
// Give it to that worker only, never to a whole module: the queues of a module need a clock that runs (a second command
// queued at the same time is stamped later and would wait forever), and their order is shared by every module in the process
public class WorkerClock : FakeTimeProvider
{
    private readonly TimeSpan _checkInterval;
    private int _finishedChecks;

    public WorkerClock(TimeSpan checkInterval) : base(DateTimeOffset.UtcNow)
    {
        _checkInterval = checkInterval;
    }

    public async Task AdvancePastCheckAsync(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, _checkInterval);

        await Eventually.WaitUntilAsync(() => Volatile.Read(ref _finishedChecks) > 0, "the first check of the worker");
        var before = Volatile.Read(ref _finishedChecks);

        Advance(time);

        await Eventually.WaitUntilAsync(() => Volatile.Read(ref _finishedChecks) > before, "the check of the worker after the advance");
    }

    // the sleep of the worker is the end of its check
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime == _checkInterval)
            Interlocked.Increment(ref _finishedChecks);

        return timer;
    }
}
