using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Integration.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Events.RelationsChanged;

// a retry publishes the same event id
public class PublishRelationsChangedNotificationHandler :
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
            e.ObjectType, Guid.Parse(e.ObjectId), e.Relation, e.SubjectType, Guid.Parse(e.SubjectId), e.SubjectRelation, isGranted: true));
    }

    public async Task HandleAsync(RelationRevokedNotification notification)
    {
        var e = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationsChangedIntegrationEvent(notification.EventIdOf<RelationsChangedIntegrationEvent>(), e.OccurredOn,
            e.ObjectType, Guid.Parse(e.ObjectId), e.Relation, e.SubjectType, Guid.Parse(e.SubjectId), e.SubjectRelation, isGranted: false));
    }
}
