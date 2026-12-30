namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// state of a stored message that is processed exactly once and retried after a failure until it succeeds, or parked
// when no retry can help or the attempts ran out;
// a CLR base class only, every message type keeps its own table
public abstract class RetryableMessage
{
    public const int MaxErrorLength = 2000;

    // set in the same SaveChanges as the effect of the message
    public DateTime? ProcessedDate { get; protected set; }

    // number of failed attempts
    public int Attempts { get; protected set; }

    // exception.ToString() of the last failure, cut to MaxErrorLength
    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string? LastError { get; protected set; }

    // the earliest next attempt; the time of creation for a new message
    public DateTime NextAttemptAt { get; protected set; }

    // set after a permanent failure or the last attempt; a parked message is neither retried nor holds back others
    public DateTime? ParkedAt { get; protected set; }

    // the request the message comes from (MessageTrace)
    public string? TraceParent { get; protected set; }

    protected RetryableMessage()
    {
    }

    protected RetryableMessage(DateTime createdAt, string? traceParent)
    {
        NextAttemptAt = createdAt;
        TraceParent = traceParent;
    }

    public void MarkProcessed(DateTime now)
    {
        ProcessedDate = now;
    }

    // puts a parked message back into its queue with all of its attempts; LastError stays to tell why it was parked
    public void Unpark(DateTime now)
    {
        ParkedAt = null;
        Attempts = 0;
        NextAttemptAt = now;
    }

    // plans the next attempt or parks the message
    public void RecordFailure(Exception error, DateTime now, RetryPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(policy);

        Attempts++;
        var text = error.ToString();
        LastError = text.Length > MaxErrorLength ? text[..MaxErrorLength] : text;

        if (RetryPolicy.IsPermanent(error) || Attempts >= policy.MaxAttempts)
            ParkedAt = now;
        else
            NextAttemptAt = now + policy.GetDelay(Attempts);
    }
}
