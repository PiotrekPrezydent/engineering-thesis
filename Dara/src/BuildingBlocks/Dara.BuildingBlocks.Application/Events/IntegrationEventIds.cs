using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.Application.Events;

public static class IntegrationEventIds
{
    // the id of the integration event published from this notification: the same on every retry, so the inboxes drop the
    // repeat, and different for every type of event, so a module that listens to two of them gets both; a notification
    // publishes at most one event of a type. The name has no namespace, so moving the type keeps the ids
    public static Guid EventIdOf<TEvent>(this IDomainEventNotification notification) where TEvent : IIntegrationEvent
    {
        byte[] source = [.. notification.NotificationId.ToByteArray(), .. Encoding.UTF8.GetBytes(typeof(TEvent).Name)];
        return new Guid(SHA256.HashData(source).AsSpan(0, 16));
    }
}
