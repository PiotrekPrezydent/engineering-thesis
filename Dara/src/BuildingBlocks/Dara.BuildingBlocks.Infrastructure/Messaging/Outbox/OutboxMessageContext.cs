namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;

// the outbox message processed in the current scope, for notification handlers that need more than its content
public class OutboxMessageContext
{
    OutboxMessage? _message;

    public long Sequence => Message.Sequence;
    public DateTime OccurredOn => Message.OccurredOn;

    OutboxMessage Message => _message ?? throw new InvalidOperationException("No outbox message is processed in this scope");

    public void Set(OutboxMessage message)
    {
        _message = message;
    }
}
