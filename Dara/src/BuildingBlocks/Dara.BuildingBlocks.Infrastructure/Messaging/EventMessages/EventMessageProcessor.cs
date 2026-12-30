using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;

public abstract class EventMessageProcessor<TMessage> : IEventMessageProcessor<TMessage> where TMessage : EventMessage
{
    private readonly DbContext _context;
    private readonly ModuleMessagingOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;

    protected EventMessageProcessor(DbContext context, ModuleMessagingOptions options, TimeProvider timeProvider, ILogger logger)
    {
        _context = context;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    // reads the event of the message and gives it to its handlers in this scope
    protected abstract Task HandleAsync(TMessage message);

    public async Task ProcessSingleMessageAsync(Guid messageId, CancellationToken cancellationToken)
    {
        if (await FindWaitingAsync(messageId, cancellationToken) is not { } message)
            return;

        using var trace = MessageTrace.Continue(message.Type, message.TraceParent);
        _logger.LogDebug("Processing message {MessageId} {MessageType}: {Content}", messageId, message.Type, message.Content);

        await HandleAsync(message);

        // one SaveChanges: ProcessedDate together with the internal commands the handlers queued in this scope
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        message.MarkProcessed(now);
        await _context.SaveChangesAsync(CancellationToken.None);

        _logger.LogDebug("Processed message {MessageId} {Seconds} s after its event", messageId, (now - message.OccurredOn).TotalSeconds);
    }

    public async Task RecordFailureAsync(Guid messageId, Exception error, CancellationToken cancellationToken)
    {
        if (await FindWaitingAsync(messageId, cancellationToken) is not { } message)
            return;

        using var trace = MessageTrace.Continue(message.Type, message.TraceParent);
        message.RecordFailure(error, _timeProvider.GetUtcNow().UtcDateTime, _options.Retry);
        await _context.SaveChangesAsync(cancellationToken);

        if (message.ParkedAt != null)
            _logger.LogError(error, "Message {MessageId} {MessageType} failed {Attempts} time(s), it is parked", messageId, message.Type, message.Attempts);
        else
            _logger.LogWarning("Message {MessageId} {MessageType} failed {Attempts} time(s), next attempt at {NextAttemptAt:O}", messageId, message.Type, message.Attempts, message.NextAttemptAt);
    }

    private async Task<TMessage?> FindWaitingAsync(Guid messageId, CancellationToken cancellationToken)
    {
        var message = await _context.Set<TMessage>().FindAsync([messageId], cancellationToken);
        return message is { ProcessedDate: null, ParkedAt: null } ? message : null;
    }
}
