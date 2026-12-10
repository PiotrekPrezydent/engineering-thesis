namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;

public class OutboxMessage : RetryableMessage
{
    public Guid Id { get; private set; }
    public DateTime OccurredOn { get; private set; }

    // given by the database at insert; orders the messages of one module
    public long Sequence { get; private set; }
    
    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Type { get; private set; }
    
    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Content { get;  private set; }
    
    public OutboxMessage(Guid id, DateTime occurredOn, string type, string content) : base(occurredOn)
    {
        Id = id;
        OccurredOn = occurredOn;
        Type = type;
        Content = content;
    }

    // only before the message is stored
    public void SetContent(string content)
    {
        Content = content;
    }
    
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    private OutboxMessage() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
}