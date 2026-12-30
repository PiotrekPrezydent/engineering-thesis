using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Domain.Exceptions;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// delay after the n-th failure = min(BaseDelay * 2^(n-1), MaxDelay); a message with a permanent failure or with
// MaxAttempts failures is not retried any more, it is parked and stays in its table
public sealed record RetryPolicy
{
    // about an hour with delays from a second to five minutes
    public const int DefaultMaxAttempts = 20;

    public TimeSpan BaseDelay { get; }
    public TimeSpan MaxDelay { get; }
    public int MaxAttempts { get; }

    public RetryPolicy(TimeSpan baseDelay, TimeSpan maxDelay, int maxAttempts = DefaultMaxAttempts)
    {
        if (baseDelay < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(baseDelay), "The base delay cannot be negative.");
        if (maxDelay < baseDelay)
            throw new ArgumentOutOfRangeException(nameof(maxDelay), "The maximum delay cannot be shorter than the base delay.");
        if (maxAttempts < 1)
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), "A message needs at least one attempt.");

        BaseDelay = baseDelay;
        MaxDelay = maxDelay;
        MaxAttempts = maxAttempts;
    }

    public TimeSpan GetDelay(int failedAttempts)
    {
        if (failedAttempts < 1)
            return TimeSpan.Zero;

        // 2^62 ticks would overflow long, and any delay of 2^30 base delays is far above a sensible maximum
        var exponent = Math.Min(failedAttempts - 1, 30);
        var ticks = BaseDelay.Ticks * Math.Pow(2, exponent);

        return ticks >= MaxDelay.Ticks ? MaxDelay : TimeSpan.FromTicks((long)ticks);
    }

    // a broken domain rule or a missing entity gives the same answer on every attempt; everything else is worth a retry,
    // also a lost race for the same data (ConcurrencyConflictException); the event bus throws the errors of several
    // handlers together, and one that may pass is enough for a retry
    public static bool IsPermanent(Exception error) => error switch
    {
        PermanentFailureException or BaseDomainException => true,
        AggregateException { InnerExceptions.Count: > 0 } several => several.InnerExceptions.All(IsPermanent),
        _ => false
    };
}
