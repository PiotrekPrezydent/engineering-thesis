using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;

public interface IInboxRepository : IEventMessageRepository<InboxMessage>
{
    Task<bool> ExistsAsync(Guid messageId, CancellationToken ct);
}
