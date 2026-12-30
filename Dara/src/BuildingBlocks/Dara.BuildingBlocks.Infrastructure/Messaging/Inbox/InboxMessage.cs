using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;

public class InboxMessage : EventMessage
{
    public InboxMessage(Guid id, DateTime occurredOn, string type, string content, string? traceParent) : base(id, occurredOn, type, content, traceParent)
    {
    }
}
