using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Clients.Events;

namespace Dara.Modules.Identity.Application.RevokeClient;

public record UserClientRevokedNotification : DomainEventNotificationBase<UserClientRevokedDomainEvent>
{
    public UserClientRevokedNotification(Guid notificationId, UserClientRevokedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
