namespace Dara.BuildingBlocks.Infrastructure.Messaging.Retention;

// how long a module keeps its processed messages; the pending and the parked ones stay whatever their age
public sealed record RetentionPolicy
{
    // the outbox and the internal commands, kept only to look into a problem
    public TimeSpan Processed { get; }

    // the inbox knows a repeated event by its row, so the row has to outlive the longest retry of a publisher
    // (about an hour by default); the publisher is another module, so nothing here can compare the two
    public TimeSpan Inbox { get; }

    // time between two rounds of deletion
    public TimeSpan Interval { get; }

    public RetentionPolicy(TimeSpan processed, TimeSpan inbox, TimeSpan interval)
    {
        if (processed <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(processed), "The retention of processed messages must be positive.");
        if (inbox <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(inbox), "The retention of the inbox must be positive.");
        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(interval), "The interval of the deletion must be positive.");

        Processed = processed;
        Inbox = inbox;
        Interval = interval;
    }
}
