using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Authorization.Integration.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Events.RelationsChanged;

// a retry publishes the same event id
internal class PublishRelationsChangedNotificationHandler :
    IDomainEventNotificationHandler<RelationGrantedNotification>,
    IDomainEventNotificationHandler<RelationRevokedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishRelationsChangedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(RelationGrantedNotification notification)
    {
        var e = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationsChangedIntegrationEvent(notification.EventIdOf<RelationsChangedIntegrationEvent>(), e.OccurredOn,
            e.Object.Type, e.Object.Id, e.Subject.Type, e.Subject.Id, e.Subject.Relation));
    }

    public async Task HandleAsync(RelationRevokedNotification notification)
    {
        var e = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationsChangedIntegrationEvent(notification.EventIdOf<RelationsChangedIntegrationEvent>(), e.OccurredOn,
            e.Object.Type, e.Object.Id, e.Subject.Type, e.Subject.Id, e.Subject.Relation));
    }
}
