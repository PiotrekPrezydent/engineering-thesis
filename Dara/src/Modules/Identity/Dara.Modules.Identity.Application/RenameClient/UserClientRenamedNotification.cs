using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Clients.Events;

namespace Dara.Modules.Identity.Application.RenameClient;

public record UserClientRenamedNotification : DomainEventNotificationBase<UserClientRenamedDomainEvent>
{
    public UserClientRenamedNotification(Guid notificationId, UserClientRenamedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
