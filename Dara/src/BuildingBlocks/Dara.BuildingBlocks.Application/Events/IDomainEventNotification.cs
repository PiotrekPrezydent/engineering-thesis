namespace Dara.BuildingBlocks.Application.Events;

public interface IDomainEventNotification
{
    Guid NotificationId { get; }
}

public interface IDomainEventNotification<out TEvent> : IDomainEventNotification
{
    TEvent DomainEvent { get; }
}
