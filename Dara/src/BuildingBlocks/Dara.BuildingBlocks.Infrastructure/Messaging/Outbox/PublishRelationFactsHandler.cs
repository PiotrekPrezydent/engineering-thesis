using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;

public class PublishRelationFactsHandler : IDomainEventNotificationHandler<RelationFactsNotification>
{
    private readonly IEventBus _eventBus;
    private readonly OutboxMessageContext _messageContext;
    private readonly IModuleCompositionRoot _compositionRoot;

    public PublishRelationFactsHandler(IEventBus eventBus, OutboxMessageContext messageContext, IModuleCompositionRoot compositionRoot)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
        _compositionRoot = compositionRoot;
    }

    // a retry publishes the same event id, so the inbox of the receiver drops the repeat
    public Task HandleAsync(RelationFactsNotification notification)
    {
        return _eventBus.PublishAsync(new RelationFactsChangedIntegrationEvent(
            notification.NotificationId,
            _messageContext.OccurredOn,
            _compositionRoot.GetModuleName(),
            _messageContext.Sequence,
            notification.Facts.Select(f => f.ToData()).ToList()));
    }
}
