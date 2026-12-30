using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

public abstract class EventMessageRepository<TMessage> : IEventMessageRepository<TMessage> where TMessage : EventMessage
{
    protected DbSet<TMessage> Messages { get; }

    protected EventMessageRepository(DbContext context)
    {
        Messages = context.Set<TMessage>();
    }

    protected virtual IOrderedQueryable<TMessage> InOrder(IQueryable<TMessage> messages)
    {
        return messages.OrderBy(m => m.OccurredOn);
    }

    public async Task<IReadOnlyList<Guid>> GetPendingMessagesAsync(int batchSize, DateTime now, IReadOnlyCollection<Guid> except, CancellationToken ct)
    {
        return await InOrder(Messages.Where(m => m.ProcessedDate == null && m.ParkedAt == null && m.NextAttemptAt <= now && !except.Contains(m.Id)))
            .Select(m => m.Id)
            .Take(batchSize)
            .ToListAsync(ct);
    }

    public async Task<DateTime?> GetNextAttemptAtAsync(IReadOnlyCollection<Guid> except, CancellationToken ct)
    {
        return await Messages
            .Where(m => m.ProcessedDate == null && m.ParkedAt == null && !except.Contains(m.Id))
            .Select(m => (DateTime?)m.NextAttemptAt)
            .MinAsync(ct);
    }

    public async Task AddAsync(TMessage message, CancellationToken ct)
    {
        await Messages.AddAsync(message, ct);
    }
}
