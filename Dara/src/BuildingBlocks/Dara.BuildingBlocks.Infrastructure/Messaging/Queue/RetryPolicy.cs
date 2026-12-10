using Dara.BuildingBlocks.Application.Exceptions;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// delay after the n-th failure = min(BaseDelay * 2^(n-1), MaxDelay); no limit of attempts; a message with
// a permanent failure is not retried, it is parked and stays in its table
public sealed record RetryPolicy
{
    public TimeSpan BaseDelay { get; }
    public TimeSpan MaxDelay { get; }

    public RetryPolicy(TimeSpan baseDelay, TimeSpan maxDelay)
    {
        if (baseDelay < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(baseDelay), "The base delay cannot be negative.");
        if (maxDelay < baseDelay)
            throw new ArgumentOutOfRangeException(nameof(maxDelay), "The maximum delay cannot be shorter than the base delay.");

        BaseDelay = baseDelay;
        MaxDelay = maxDelay;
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

    // everything else is worth a retry, also a lost race for the same data (ConcurrencyConflictException)
    public static bool IsPermanent(Exception error) => error is PermanentFailureException;
}
