using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;

public class OutboxRepository<TDbContext> : EventMessageRepository<OutboxMessage> where TDbContext : DbContext
{
    public OutboxRepository(TDbContext context) : base(context)
    {
    }

    // events of one moment leave in the order of their numbers
    protected override IOrderedQueryable<OutboxMessage> InOrder(IQueryable<OutboxMessage> messages)
    {
        return base.InOrder(messages).ThenBy(m => m.Sequence);
    }
}
