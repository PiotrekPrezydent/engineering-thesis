namespace Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;

public interface IInboxRepository
{
    // messages ready for an attempt now (not processed, not parked, their retry is due), the oldest first;
    // a message waiting for a retry does not hold back the later ones
    Task<IReadOnlyList<Guid>> GetPendingMessagesAsync(int batchSize, DateTime now, IReadOnlyCollection<Guid> except, CancellationToken ct);

    // the earliest NextAttemptAt of a message neither processed nor parked, null when none waits
    Task<DateTime?> GetNextAttemptAtAsync(IReadOnlyCollection<Guid> except, CancellationToken ct);
    
    public Task AddAsync(InboxMessage message, CancellationToken ct);

    Task<bool> ExistsAsync(Guid messageId, CancellationToken ct);
}