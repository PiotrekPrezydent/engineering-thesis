namespace Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

public interface IEventMessageRepository<TMessage> where TMessage : EventMessage
{
    // messages ready for an attempt now (not processed, not parked, their retry is due), the oldest first;
    // a message waiting for a retry does not hold back the later ones
    Task<IReadOnlyList<Guid>> GetPendingMessagesAsync(int batchSize, DateTime now, IReadOnlyCollection<Guid> except, CancellationToken ct);

    // the earliest NextAttemptAt of a message neither processed nor parked, null when none waits
    Task<DateTime?> GetNextAttemptAtAsync(IReadOnlyCollection<Guid> except, CancellationToken ct);

    Task AddAsync(TMessage message, CancellationToken ct);
}
