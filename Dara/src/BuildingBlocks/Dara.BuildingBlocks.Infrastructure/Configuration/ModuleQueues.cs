using Dara.BuildingBlocks.Infrastructure.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Processing.InternalCommands;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration;

// unprocessed messages of the three queues of a module (outbox, inbox, internal commands); Failed is the type of a
// message with a failed attempt, null when none failed
public sealed record ModuleQueuesState(int Pending, string? Failed)
{
    public bool IsEmpty => Pending == 0;
}

public static class ModuleQueues
{
    // read in a scope of the module, like its background workers do
    public static async Task<ModuleQueuesState> ReadQueuesAsync(this IModuleCompositionRoot root, CancellationToken cancellationToken)
    {
        await using var scope = root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();

        var outbox = await ReadAsync(context.Set<OutboxMessage>().AsNoTracking(), m => "outbox " + m.Type, cancellationToken);
        var inbox = await ReadAsync(context.Set<InboxMessage>().AsNoTracking(), m => "inbox " + m.Type, cancellationToken);
        var commands = await ReadAsync(context.Set<InternalCommand>().AsNoTracking(), c => "internal command " + c.Type, cancellationToken);

        return new ModuleQueuesState(outbox.Pending + inbox.Pending + commands.Pending, outbox.Failed ?? inbox.Failed ?? commands.Failed);
    }

    private static async Task<ModuleQueuesState> ReadAsync<TMessage>(IQueryable<TMessage> messages, Func<TMessage, string> describe,
        CancellationToken cancellationToken) where TMessage : RetryableMessage
    {
        var pending = messages.Where(m => m.ProcessedDate == null);
        var count = await pending.CountAsync(cancellationToken);
        if (count == 0)
            return new ModuleQueuesState(0, null);

        var failed = await pending.Where(m => m.Attempts > 0).FirstOrDefaultAsync(cancellationToken);
        return new ModuleQueuesState(count, failed is null ? null : describe(failed));
    }
}
