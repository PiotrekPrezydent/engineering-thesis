namespace Dara.Plugins.Clock.State;

// the running timers of the plugin process, by label without regard to case; a new instance of the plugin class serves
// each call, so the board is static. A timer lives until it rings, is cancelled or the plugin process ends
internal static class TimerBoard
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, Entry> Running = new(StringComparer.OrdinalIgnoreCase);

    public static DateTimeOffset Start(string label, TimeSpan duration, int maxTimers, Action<string> ring)
    {
        lock (Gate)
        {
            if (Running.ContainsKey(label))
                throw new InvalidOperationException($"a timer {label} already runs, cancel it first");

            if (Running.Count >= maxTimers)
                throw new InvalidOperationException($"{Running.Count} timers already run, the most this device allows");

            var entry = new Entry(DateTimeOffset.Now + duration, new CancellationTokenSource());
            Running[label] = entry;
            _ = RingLater(label, entry, duration, ring);
            return entry.DueAt;
        }
    }

    public static bool Cancel(string label)
    {
        lock (Gate)
        {
            if (!Running.Remove(label, out var entry))
                return false;

            entry.Cancellation.Cancel();
            entry.Cancellation.Dispose();
            return true;
        }
    }

    public static IReadOnlyList<(string Label, DateTimeOffset DueAt)> List()
    {
        lock (Gate)
        {
            return Running.OrderBy(timer => timer.Value.DueAt).Select(timer => (timer.Key, timer.Value.DueAt)).ToList();
        }
    }

    // rings only when the timer is still on the board, so a timer cancelled at the last moment stays silent
    private static async Task RingLater(string label, Entry entry, TimeSpan duration, Action<string> ring)
    {
        try
        {
            await Task.Delay(duration, entry.Cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        lock (Gate)
        {
            if (!Running.TryGetValue(label, out var current) || !ReferenceEquals(current, entry))
                return;

            Running.Remove(label);
            entry.Cancellation.Dispose();
        }

        ring(label);
    }

    private sealed record Entry(DateTimeOffset DueAt, CancellationTokenSource Cancellation);
}
