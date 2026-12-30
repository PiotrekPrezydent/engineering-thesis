using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;

public class OutboxMessage : EventMessage
{
    // given by the database at insert; orders the messages of one module
    public long Sequence { get; private set; }

    public OutboxMessage(Guid id, DateTime occurredOn, string type, string content, string? traceParent) : base(id, occurredOn, type, content, traceParent)
    {
    }
}
