using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Retention.Services;

// one per module: deletes the messages processed longer ago than their retention, right after the start and then every
// Interval; a failed round is logged and the next one tries again
public class ProcessedMessagesCleaner : BackgroundService
{
    // below the number of row locks at which sql server locks the whole table
    private const int BatchSize = 1000;

    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly RetentionPolicy _retention;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProcessedMessagesCleaner> _logger;

    public ProcessedMessagesCleaner(IModuleCompositionRoot compositionRoot, ModuleMessagingConfiguration options, TimeProvider timeProvider, ILogger<ProcessedMessagesCleaner> logger)
    {
        _compositionRoot = compositionRoot;
        _retention = options.Retention;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsRelational())
            return;

        using var timer = new PeriodicTimer(_retention.Interval, _timeProvider);
        try
        {
            do
            {
                try
                {
                    await DeleteProcessedMessagesAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Error deleting processed messages");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    // only a relational database has a bulk delete; tests may give the module another one
    private bool IsRelational()
    {
        using var scope = _compositionRoot.CreateScope();
        return scope.ServiceProvider.GetRequiredService<DbContext>().Database.IsRelational();
    }

    private async Task DeleteProcessedMessagesAsync(CancellationToken stoppingToken)
    {
        await using var scope = _compositionRoot.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var outbox = await DeleteAsync(context.Set<OutboxMessage>(), now - _retention.Processed, stoppingToken);
        var commands = await DeleteAsync(context.Set<InternalCommand>(), now - _retention.Processed, stoppingToken);
        var inbox = await DeleteAsync(context.Set<InboxMessage>(), now - _retention.Inbox, stoppingToken);

        if (outbox + commands + inbox > 0)
            _logger.LogInformation("Deleted processed messages: {Outbox} outbox, {Inbox} inbox, {Commands} internal commands", outbox, inbox, commands);
    }

    // the oldest first, in small batches, each in its own transaction, so the workers never wait long for the table; a
    // batch is a range of dates, because a delete of the first rows of an order may scan the whole table
    private static async Task<int> DeleteAsync<TMessage>(DbSet<TMessage> messages, DateTime processedBefore, CancellationToken ct) where TMessage : RetryableMessage
    {
        var deleted = 0;
        while (await messages.Where(m => m.ProcessedDate < processedBefore)
                   .OrderBy(m => m.ProcessedDate)
                   .Take(BatchSize)
                   .MaxAsync(m => m.ProcessedDate, ct) is { } last)
            deleted += await messages.Where(m => m.ProcessedDate <= last).ExecuteDeleteAsync(ct);

        return deleted;
    }
}
