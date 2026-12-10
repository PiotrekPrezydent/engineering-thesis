using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Clients.Events;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRevoked;

public record ClientRevokedNotification : DomainEventNotificationBase<ClientRevokedDomainEvent>
{
    public ClientRevokedNotification(Guid notificationId, ClientRevokedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
