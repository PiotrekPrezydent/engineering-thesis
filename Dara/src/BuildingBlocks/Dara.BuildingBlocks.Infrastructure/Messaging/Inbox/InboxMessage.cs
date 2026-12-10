using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;

public class InboxMessage : RetryableMessage
{
    public Guid Id { get; private set; }
    public DateTime OccurredOn { get; private set; }

    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Type { get; private set; }
    
    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Content { get; private set; }
    
    public InboxMessage(Guid id, DateTime occurredOn, string type, string content) : base(occurredOn)
    {
        Id = id;
        OccurredOn = occurredOn;
        Type = type;
        Content = content;
    }
    
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    private InboxMessage() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
}