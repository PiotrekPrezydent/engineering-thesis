using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

// an event stored to be handled later: the outbox keeps those of its own module, the inbox those of the other modules;
// a CLR base class only, each keeps its own table
public abstract class EventMessage : RetryableMessage
{
    public Guid Id { get; private set; }
    public DateTime OccurredOn { get; private set; }

    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Type { get; private set; }

    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Content { get; private set; }

    protected EventMessage(Guid id, DateTime occurredOn, string type, string content, string? traceParent) : base(occurredOn, traceParent)
    {
        Id = id;
        OccurredOn = occurredOn;
        Type = type;
        Content = content;
    }
}
