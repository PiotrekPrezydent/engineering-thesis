using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Services;

public class OutboxMessageProcessor : IOutboxMessageProcessor
{
    private readonly DbContext _context;
    private readonly IHandlersResolver _handlersResolver;
    private readonly IOutboxMessagesTypeMapper _typeMapper;
    private readonly OutboxMessageContext _messageContext;
    private readonly ModuleMessagingConfiguration _options;
    private readonly TimeProvider _timeProvider;
    
    private readonly ILogger<OutboxMessageProcessor> _logger;


    public OutboxMessageProcessor(DbContext context, IHandlersResolver handlersResolver, IOutboxMessagesTypeMapper typeMapper, OutboxMessageContext messageContext, ModuleMessagingConfiguration options, TimeProvider timeProvider,  ILogger<OutboxMessageProcessor> logger)
    {
        _context = context;
        _handlersResolver = handlersResolver;
        _typeMapper = typeMapper;
        _messageContext = messageContext;
        _options = options;
        _timeProvider = timeProvider;

        _logger = logger;
    }

    public async Task ProcessSingleMessageAsync(Guid messageId, CancellationToken stoppingToken)
    {
        var message = await _context.Set<OutboxMessage>().FindAsync([messageId], stoppingToken);
        if (message == null || message.ProcessedDate != null || message.ParkedAt != null)
            return;

        _logger.LogDebug($"STARTING PROCESSING MESSAGE: {messageId} \n\tWITH TYPE: {message.Type} \n\tWITH CONTENT: {message.Content}");
        
        var notification = MessageContentReader.Read<IDomainEventNotification>(message.Type, message.Content, _typeMapper.GetTypeForMessageWithTypeName);

        _messageContext.Set(message);
        await DispatchDomainEventNotificationAsync((dynamic)notification);
        // one SaveChanges: ProcessedDate together with the internal commands the handlers queued in this scope
        message.MarkProcessed(_timeProvider.GetUtcNow().UtcDateTime);
        
        await _context.SaveChangesAsync(CancellationToken.None);
        
        _logger.LogDebug($"PROCESSED MESSAGE {messageId} IN {(message.ProcessedDate! - message.OccurredOn).Value.TotalSeconds}");
    }
    
    public async Task RecordFailureAsync(Guid messageId, Exception error, CancellationToken ct)
    {
        var message = await _context.Set<OutboxMessage>().FindAsync([messageId], ct);
        if (message == null || message.ProcessedDate != null || message.ParkedAt != null)
            return;

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (RetryPolicy.IsPermanent(error))
        {
            message.Park(error, now);
            await _context.SaveChangesAsync(ct);
            _logger.LogError(error, "MESSAGE {MessageId} {MessageType} CANNOT BE PROCESSED, IT IS PARKED", messageId, message.Type);
            return;
        }

        message.RecordFailure(error, now, _options.Retry);
        await _context.SaveChangesAsync(ct);

        _logger.LogWarning("MESSAGE {MessageId} {MessageType} FAILED {Attempts} TIME(S), NEXT ATTEMPT AT {NextAttemptAt:O}", messageId, message.Type, message.Attempts, message.NextAttemptAt);
    }

    async Task DispatchDomainEventNotificationAsync<TDomainEventNotification>(TDomainEventNotification notification) where TDomainEventNotification : IDomainEventNotification
    {
        var handlers = _handlersResolver.GetDomainEventNotificationHandlers<TDomainEventNotification>();
        foreach (var handler in handlers)
            await handler.HandleAsync(notification);
    }
}