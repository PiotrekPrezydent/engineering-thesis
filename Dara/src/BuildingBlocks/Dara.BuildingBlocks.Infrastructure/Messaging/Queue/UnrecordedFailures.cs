using System.Collections.Concurrent;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// messages whose failure could not be stored: their rows still say that they are ready, so the worker keeps the time of the next
// attempt here and does not try them in a loop; after a restart they are ready at once
internal sealed class UnrecordedFailures
{
    private readonly RetryPolicy _policy;
    private readonly ConcurrentDictionary<Guid, (int Attempts, DateTime NextAttemptAt)> _failures = new();

    public UnrecordedFailures(RetryPolicy policy)
    {
        _policy = policy;
    }

    public void Add(Guid id, DateTime now)
    {
        _failures.AddOrUpdate(id, _ => (1, now + _policy.GetDelay(1)), (_, last) => (last.Attempts + 1, now + _policy.GetDelay(last.Attempts + 1)));
    }

    // the message is done or its row knows about the failure
    public void Remove(Guid id)
    {
        _failures.TryRemove(id, out _);
    }

    public DateTime? FindNextAttemptAt(Guid id)
    {
        return _failures.TryGetValue(id, out var failure) ? failure.NextAttemptAt : null;
    }

    public IReadOnlyDictionary<Guid, DateTime> GetWaiting(DateTime now)
    {
        return _failures.Where(f => f.Value.NextAttemptAt > now).ToDictionary(f => f.Key, f => f.Value.NextAttemptAt);
    }
}
