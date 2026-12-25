using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Testing;

// a message is processed together with what it queues, so with empty queues nothing more happens in the module on its own
public static class EmptyQueues
{
    public static Task WaitForEmptyQueuesAsync(this IModuleCompositionRoot root, CancellationToken cancellationToken)
    {
        return Eventually.WaitUntilAsync(async () =>
        {
            // the queues are read one after another, so work may move to one that was already read; then a message was added
            var before = await CountMessagesAsync(root, cancellationToken);
            return (await root.ReadQueuesAsync(cancellationToken)).IsEmpty && await CountMessagesAsync(root, cancellationToken) == before;
        }, "empty queues of the module");
    }

    private static async Task<int> CountMessagesAsync(IModuleCompositionRoot root, CancellationToken cancellationToken)
    {
        await using var scope = root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();
        return await context.Set<OutboxMessage>().CountAsync(cancellationToken)
               + await context.Set<InboxMessage>().CountAsync(cancellationToken)
               + await context.Set<InternalCommand>().CountAsync(cancellationToken);
    }
}
