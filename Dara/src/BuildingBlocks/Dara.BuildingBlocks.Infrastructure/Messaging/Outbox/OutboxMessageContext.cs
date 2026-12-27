using Dara.BuildingBlocks.Application.Messaging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;

public class OutboxMessageContext : IOutboxMessageContext
{
    OutboxMessage? _message;

    public long Sequence => Message.Sequence;

    OutboxMessage Message => _message ?? throw new InvalidOperationException("No outbox message is processed in this scope");

    public void Set(OutboxMessage message)
    {
        _message = message;
    }
}
