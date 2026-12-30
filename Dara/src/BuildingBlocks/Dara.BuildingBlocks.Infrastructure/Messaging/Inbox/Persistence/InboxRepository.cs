using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;

public class InboxRepository<TDbContext> : EventMessageRepository<InboxMessage>, IInboxRepository where TDbContext : DbContext
{
    public InboxRepository(TDbContext context) : base(context)
    {
    }

    public async Task<bool> ExistsAsync(Guid messageId, CancellationToken ct)
    {
        return await Messages.AnyAsync(m => m.Id == messageId, ct);
    }
}
