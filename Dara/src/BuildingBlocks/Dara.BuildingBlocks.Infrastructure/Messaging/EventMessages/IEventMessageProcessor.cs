namespace Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

public interface IEventMessageProcessor<TMessage> where TMessage : EventMessage
{
    Task ProcessSingleMessageAsync(Guid messageId, CancellationToken cancellationToken);

    // call in a new scope after ProcessSingleMessageAsync threw, so nothing tracked by the failed attempt is saved
    Task RecordFailureAsync(Guid messageId, Exception error, CancellationToken cancellationToken);
}
