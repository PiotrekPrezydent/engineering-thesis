using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Services;

public class OutboxMessageProcessor : EventMessageProcessor<OutboxMessage>
{
    private readonly IHandlersResolver _handlersResolver;
    private readonly IOutboxMessagesTypeMapper _typeMapper;
    private readonly MessageSerializer _serializer;
    private readonly OutboxMessageContext _messageContext;

    public OutboxMessageProcessor(DbContext context, IHandlersResolver handlersResolver, IOutboxMessagesTypeMapper typeMapper,
        MessageSerializer serializer, OutboxMessageContext messageContext, ModuleMessagingOptions options, TimeProvider timeProvider,
        ILogger<OutboxMessageProcessor> logger)
        : base(context, options, timeProvider, logger)
    {
        _handlersResolver = handlersResolver;
        _typeMapper = typeMapper;
        _serializer = serializer;
        _messageContext = messageContext;
    }

    protected override async Task HandleAsync(OutboxMessage message)
    {
        var notification = _serializer.Read<IDomainEventNotification>(message.Type, message.Content, _typeMapper.GetTypeForMessageWithTypeName);
        _messageContext.Set(message);

        // dynamic calls the method with the type of the notification, its handlers are registered for that type
        await DispatchAsync((dynamic)notification);
    }

    private async Task DispatchAsync<TNotification>(TNotification notification) where TNotification : IDomainEventNotification
    {
        foreach (var handler in _handlersResolver.GetDomainEventNotificationHandlers<TNotification>())
            await handler.HandleAsync(notification);
    }
}
