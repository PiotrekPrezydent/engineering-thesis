using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Clients.Events;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRenamed;

public record ClientRenamedNotification : DomainEventNotificationBase<ClientRenamedDomainEvent>
{
    public ClientRenamedNotification(Guid notificationId, ClientRenamedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
