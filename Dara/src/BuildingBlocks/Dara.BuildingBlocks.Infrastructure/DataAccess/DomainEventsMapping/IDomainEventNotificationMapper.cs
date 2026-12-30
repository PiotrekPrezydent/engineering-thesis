namespace Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;

public interface IDomainEventNotificationMapper
{
    public Type? GetNotificationTypeForDomainEvent(Type domainEventType);
}
