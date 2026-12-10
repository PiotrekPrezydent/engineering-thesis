using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Clients.Events;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRegistered;

public record ClientRegisteredNotification : DomainEventNotificationBase<ClientRegisteredDomainEvent>
{
    public ClientRegisteredNotification(Guid notificationId, ClientRegisteredDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
