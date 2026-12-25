namespace Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;

public class DomainEventNotificationMapper : IDomainEventNotificationMapper
{
    private readonly IDictionary<Type, Type> _map;

    public DomainEventNotificationMapper(IDictionary<Type, Type> map)
    {
        _map = map;
    }

    public Type? GetNotificationTypeForDomainEvent(Type domainEventType)
    {
        return _map.TryGetValue(domainEventType, out var notificationType) 
            ? notificationType 
            : null;
    }
}
