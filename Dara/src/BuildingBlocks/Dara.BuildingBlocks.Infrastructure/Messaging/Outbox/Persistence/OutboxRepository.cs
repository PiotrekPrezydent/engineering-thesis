using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;

public class OutboxRepository<TDbcontext> : IOutboxRepository where TDbcontext : DbContext
{
    private readonly TDbcontext _dbContext;

    public OutboxRepository(TDbcontext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Guid>> GetPendingMessagesAsync(int batchSize, DateTime now, IReadOnlyCollection<Guid> except, CancellationToken ct)
    {
        return await _dbContext.Set<OutboxMessage>()
            .Where(m => m.ProcessedDate == null && m.ParkedAt == null && m.NextAttemptAt <= now && !except.Contains(m.Id))
            .OrderBy(m => m.OccurredOn)
            .ThenBy(m => m.Sequence)
            .Select(m=>m.Id)
            .Take(batchSize)
            .ToListAsync(ct);
    }

    public async Task<DateTime?> GetNextAttemptAtAsync(IReadOnlyCollection<Guid> except, CancellationToken ct)
    {
        return await _dbContext.Set<OutboxMessage>()
            .Where(m => m.ProcessedDate == null && m.ParkedAt == null && !except.Contains(m.Id))
            .Select(m => (DateTime?)m.NextAttemptAt)
            .MinAsync(ct);
    }

    public async Task AddAsync(OutboxMessage message, CancellationToken ct)
    {
        await _dbContext.Set<OutboxMessage>().AddAsync(message, ct);
    }
}