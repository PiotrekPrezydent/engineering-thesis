using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.Application.Events;

public record DomainEventNotificationBase<TEvent> : IDomainEventNotification<TEvent> where TEvent : IDomainEvent
{
    // the types that already got an id from this object; a retry reads a new one from the outbox
    private readonly HashSet<Type> _typesWithId = [];

    public Guid NotificationId { get; }
    public TEvent DomainEvent { get; }
    
    public DomainEventNotificationBase(Guid notificationId, TEvent domainEvent)
    {
        NotificationId = notificationId;
        DomainEvent = domainEvent;
    }

    // the id of the integration event published from this notification: the same on every retry, so the inboxes drop the
    // repeat, and different for every type of event, so a module that listens to two of them gets both. A second event of
    // the same type would get the same id and the inboxes would drop it without a word, so it is an error here. The name
    // has no namespace, so moving the type keeps the ids
    public Guid EventIdOf<TIntegrationEvent>() where TIntegrationEvent : IIntegrationEvent
    {
        if (!_typesWithId.Add(typeof(TIntegrationEvent)))
            throw new InvalidOperationException($"{GetType().Name} publishes {typeof(TIntegrationEvent).Name} more than once");

        byte[] source = [.. NotificationId.ToByteArray(), .. Encoding.UTF8.GetBytes(typeof(TIntegrationEvent).Name)];
        return new Guid(SHA256.HashData(source).AsSpan(0, 16));
    }
}