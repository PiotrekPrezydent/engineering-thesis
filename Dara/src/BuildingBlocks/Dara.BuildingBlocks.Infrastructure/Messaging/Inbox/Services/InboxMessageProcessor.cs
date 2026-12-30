using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Services;

public class InboxMessageProcessor : EventMessageProcessor<InboxMessage>
{
    private readonly IHandlersResolver _handlersResolver;
    private readonly IInboxMessagesTypeMapper _typeMapper;
    private readonly MessageSerializer _serializer;

    public InboxMessageProcessor(DbContext context, IHandlersResolver handlersResolver, IInboxMessagesTypeMapper typeMapper,
        MessageSerializer serializer, ModuleMessagingOptions options, TimeProvider timeProvider, ILogger<InboxMessageProcessor> logger)
        : base(context, options, timeProvider, logger)
    {
        _handlersResolver = handlersResolver;
        _typeMapper = typeMapper;
        _serializer = serializer;
    }

    protected override async Task HandleAsync(InboxMessage message)
    {
        var integrationEvent = _serializer.Read<IIntegrationEvent>(message.Type, message.Content, _typeMapper.GetTypeForMessageWithTypeName);

        // dynamic calls the method with the type of the event, its handlers are registered for that type
        await DispatchAsync((dynamic)integrationEvent);
    }

    private async Task DispatchAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent) where TIntegrationEvent : IIntegrationEvent
    {
        foreach (var handler in _handlersResolver.GetIntegrationEventHandlers<TIntegrationEvent>())
            await handler.HandleAsync(integrationEvent);
    }
}
