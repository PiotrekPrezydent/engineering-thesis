namespace Dara.BuildingBlocks.Application.Events;

public interface IDomainEventNotification<out TEvent> : IDomainEventNotification
{
    TEvent DomainEvent { get; }
}
