using System.Runtime.InteropServices;

namespace Dara.Measurements.Series;

// asks the system not to fall asleep while a series runs. A closed lid, an empty battery or a person can still suspend
// the computer, so a break in the ticks of its thread is noted
public sealed class WakeKeeper : IDisposable
{
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x00000001;
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

    // a busy computer is late by less than this
    private static readonly TimeSpan ShortestPause = TimeSpan.FromSeconds(10);

    private readonly TimeProvider _clock;
    private readonly ManualResetEvent _stop = new(false);
    private readonly Thread _thread;
    private readonly Lock _lock = new();
    private List<Pause> _pauses = [];
    private long _lastTick;

    public WakeKeeper(TimeProvider clock)
    {
        _clock = clock;
        _lastTick = clock.GetTimestamp();
        // the request belongs to the thread that made it and ends with it
        _thread = new Thread(Run) { IsBackground = true, Name = "wake keeper" };
        _thread.Start();
    }

    // the pauses since the last call, with one that ended a moment ago and that the thread has not seen yet
    public IReadOnlyList<Pause> TakePauses()
    {
        lock (_lock)
        {
            NotePause();
            var pauses = _pauses;
            _pauses = [];
            return pauses;
        }
    }

    public void Dispose()
    {
        _stop.Set();
        _thread.Join();
        _stop.Dispose();
    }

    private void Run()
    {
        if (SetThreadExecutionState(Continuous | SystemRequired) == 0)
            Console.Error.WriteLine("the system did not take the request to stay awake, turn off sleep in its settings");

        while (!_stop.WaitOne(Tick))
        {
            lock (_lock)
                NotePause();
        }
    }

    private void NotePause()
    {
        var now = _clock.GetTimestamp();
        var length = _clock.GetElapsedTime(_lastTick, now);
        _lastTick = now;
        if (length >= ShortestPause)
            _pauses.Add(new Pause(_clock.GetUtcNow().UtcDateTime - length, Math.Round(length.TotalSeconds), Unit: null));
    }

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}
