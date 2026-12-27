namespace Dara.BuildingBlocks.Application.Messaging;

// the outbox message processed in the current scope, for notification handlers that need more than its content
public interface IOutboxMessageContext
{
    long Sequence { get; }
}
