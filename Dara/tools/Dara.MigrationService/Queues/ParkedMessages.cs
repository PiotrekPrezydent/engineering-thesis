using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.MigrationService.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Queues;

// puts the parked messages of the four modules back into their queues; the api may run meanwhile: its workers skip
// parked messages and notice the returned ones after their idle time at the latest
public static class ParkedMessages
{
    // the number of returned messages; each one is logged with the reason it was parked for
    public static async Task<int> RetryAsync(ModuleContexts contexts, ILogger logger, CancellationToken ct)
    {
        var returned = 0;
        foreach (var context in contexts.All)
        {
            var database = context.Database.GetDbConnection().Database;
            returned += await RetryAsync<OutboxMessage>(context, m => (m.Type, m.Id), database, "outbox", logger, ct);
            returned += await RetryAsync<InboxMessage>(context, m => (m.Type, m.Id), database, "inbox", logger, ct);
            returned += await RetryAsync<InternalCommand>(context, c => (c.Type, c.Id), database, "internal commands", logger, ct);
        }

        return returned;
    }

    private static async Task<int> RetryAsync<TMessage>(DbContext context, Func<TMessage, (string Type, Guid Id)> describe, string database, string queue,
        ILogger logger, CancellationToken ct) where TMessage : RetryableMessage
    {
        var parked = await context.Set<TMessage>().Where(m => m.ProcessedDate == null && m.ParkedAt != null).ToListAsync(ct);
        foreach (var message in parked)
            message.Unpark(DateTime.UtcNow);
        await context.SaveChangesAsync(ct);

        foreach (var message in parked)
        {
            var (type, id) = describe(message);
            logger.LogInformation("{Database} {Queue}: {Type} {Id} goes back, it was parked for: {Error}", database, queue, type, id, message.LastError?.Split('\n')[0].TrimEnd());
        }

        return parked.Count;
    }
}
