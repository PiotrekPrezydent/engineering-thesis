using System.Linq.Expressions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// the three queues of a module together (outbox, inbox, internal commands): Pending messages wait for their turn or
// a retry, Parked ones failed for good; OldestPendingAge is null when none is pending; Failed is the type of a message
// with a failed attempt, null when none failed
public sealed record ModuleQueuesState(int Pending, int Parked, TimeSpan? OldestPendingAge, string? Failed)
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
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

        var outbox = await ReadAsync(context.Set<OutboxMessage>(), m => m.OccurredOn, m => "outbox " + m.Type, cancellationToken);
        var inbox = await ReadAsync(context.Set<InboxMessage>(), m => m.OccurredOn, m => "inbox " + m.Type, cancellationToken);
        var commands = await ReadAsync(context.Set<InternalCommand>(), c => c.EnqueuedAt, c => "internal command " + c.Type, cancellationToken);

        // Min skips the queues without a pending message
        var oldest = new[] { outbox.Oldest, inbox.Oldest, commands.Oldest }.Min();
        return new ModuleQueuesState(
            outbox.Pending + inbox.Pending + commands.Pending,
            outbox.Parked + inbox.Parked + commands.Parked,
            now - oldest,
            outbox.Failed ?? inbox.Failed ?? commands.Failed);
    }

    private static async Task<(int Pending, int Parked, DateTime? Oldest, string? Failed)> ReadAsync<TMessage>(
        DbSet<TMessage> messages, Expression<Func<TMessage, DateTime?>> createdAt, Expression<Func<TMessage, string>> describe,
        CancellationToken cancellationToken) where TMessage : RetryableMessage
    {
        var unprocessed = messages.AsNoTracking().Where(m => m.ProcessedDate == null);
        var pending = unprocessed.Where(m => m.ParkedAt == null);

        return (
            await pending.CountAsync(cancellationToken),
            await unprocessed.CountAsync(m => m.ParkedAt != null, cancellationToken),
            await pending.MinAsync(createdAt, cancellationToken),
            await unprocessed.Where(m => m.Attempts > 0).Select(describe).FirstOrDefaultAsync(cancellationToken));
    }
}
