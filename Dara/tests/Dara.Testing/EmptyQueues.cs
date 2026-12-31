using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Dara.Testing;

// a message is processed together with what it queues, also in another module, so with empty queues nothing more happens on
// its own
public static class EmptyQueues
{
    // everything that happened so far has its effect in the module, a message given up fails the test
    public static Task WaitForEmptyQueuesAsync(this IModuleCompositionRoot root, CancellationToken cancellationToken) =>
        WaitUntilProcessedAsync([root], cancellationToken);

    // for a test that may make the module give a message up; how many there are
    public static async Task<int> CountGivenUpMessagesAsync(this IModuleCompositionRoot root, CancellationToken cancellationToken)
    {
        await WaitAsync([root], _ => { }, cancellationToken);
        return (await root.ReadQueuesAsync(cancellationToken)).Parked;
    }

    // the same for several modules
    public static Task WaitUntilProcessedAsync(IReadOnlyList<IModuleCompositionRoot> roots, CancellationToken cancellationToken)
    {
        return WaitAsync(roots, queues => Assert.True(queues.Parked == 0, $"a module gave up a message: {queues.Failed}"), cancellationToken);
    }

    private static async Task WaitAsync(IReadOnlyList<IModuleCompositionRoot> roots, Action<ModuleQueuesState> check, CancellationToken cancellationToken)
    {
        ModuleQueuesState? last = null;
        try
        {
            await Eventually.WaitUntilAsync(IsEverythingProcessedAsync, "empty queues");
        }
        catch (TimeoutException timeout)
        {
            throw new TimeoutException($"{timeout.Message}; the last queues read: {last}", timeout);
        }

        async Task<bool> IsEverythingProcessedAsync()
        {
            // the queues are read one after another, so work may move to one that was already read; then a message was added
            var before = await CountMessagesAsync(roots, cancellationToken);
            foreach (var root in roots)
            {
                var queues = await root.ReadQueuesAsync(cancellationToken);
                last = queues;
                check(queues);
                if (!queues.IsEmpty)
                    return false;
            }

            return await CountMessagesAsync(roots, cancellationToken) == before;
        }
    }

    private static async Task<int> CountMessagesAsync(IReadOnlyList<IModuleCompositionRoot> roots, CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var root in roots)
        {
            await using var scope = root.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<DbContext>();
            count += await context.Set<OutboxMessage>().CountAsync(cancellationToken)
                     + await context.Set<InboxMessage>().CountAsync(cancellationToken)
                     + await context.Set<InternalCommand>().CountAsync(cancellationToken);
        }

        return count;
    }
}
