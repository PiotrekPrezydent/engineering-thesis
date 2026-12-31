using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Messaging.Retention;
using Microsoft.Extensions.Configuration;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;

// how the workers of the outbox, the inbox and the internal commands of a module process and retry messages;
// the api keeps the defaults, test hosts set short delays
public sealed record ModuleMessagingOptions
{
    // messages of the outbox and the inbox taken in one pass
    public int BatchSize { get; init; } = 20;

    // the longest sleep of a worker without a signal
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromSeconds(30);

    public RetryPolicy Retry { get; init; } = new(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5));

    public RetentionPolicy Retention { get; init; } = new(TimeSpan.FromDays(7), TimeSpan.FromDays(30), TimeSpan.FromHours(1));

    // internal commands of the module executed at once
    public int InternalCommandsParallelism { get; init; } = 4;

    // pending internal commands the worker reads at first, the oldest first; more only when too few of them are ready
    public int InternalCommandsLookahead { get; init; } = 200;

    // limits of concurrency groups (IConcurrencyLimitedInternalCommand); a group without an entry has no own limit
    public IReadOnlyDictionary<string, int> ConcurrencyLimits { get; init; } = new Dictionary<string, int>();

    // a missing key keeps the value from before; retry changes only with both of its delays in the section, its limit
    // of attempts is optional; retention changes only with all of its three times
    public ModuleMessagingOptions OverriddenBy(IConfiguration section) => new()
    {
        BatchSize = section.GetValue<int?>(nameof(BatchSize)) ?? BatchSize,
        IdleTimeout = section.GetValue<TimeSpan?>(nameof(IdleTimeout)) ?? IdleTimeout,
        Retry = ReadRetry(section.GetSection(nameof(Retry))) ?? Retry,
        Retention = ReadRetention(section.GetSection(nameof(Retention))) ?? Retention,
        InternalCommandsParallelism = section.GetValue<int?>(nameof(InternalCommandsParallelism)) ?? InternalCommandsParallelism,
        InternalCommandsLookahead = section.GetValue<int?>(nameof(InternalCommandsLookahead)) ?? InternalCommandsLookahead,
        ConcurrencyLimits = section.GetSection(nameof(ConcurrencyLimits)).Get<Dictionary<string, int>>() is { Count: > 0 } limits ? limits : ConcurrencyLimits
    };

    private static RetryPolicy? ReadRetry(IConfiguration section)
    {
        return section.GetValue<TimeSpan?>(nameof(RetryPolicy.BaseDelay)) is { } baseDelay && section.GetValue<TimeSpan?>(nameof(RetryPolicy.MaxDelay)) is { } maxDelay
            ? new RetryPolicy(baseDelay, maxDelay, section.GetValue<int?>(nameof(RetryPolicy.MaxAttempts)) ?? RetryPolicy.DefaultMaxAttempts)
            : null;
    }

    private static RetentionPolicy? ReadRetention(IConfiguration section)
    {
        return section.GetValue<TimeSpan?>(nameof(RetentionPolicy.Processed)) is { } processed && section.GetValue<TimeSpan?>(nameof(RetentionPolicy.Inbox)) is { } inbox
            && section.GetValue<TimeSpan?>(nameof(RetentionPolicy.Interval)) is { } interval
            ? new RetentionPolicy(processed, inbox, interval)
            : null;
    }
}
