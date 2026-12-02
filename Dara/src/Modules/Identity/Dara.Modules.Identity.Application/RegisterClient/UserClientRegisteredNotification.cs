using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Clients.Events;

namespace Dara.Modules.Identity.Application.RegisterClient;

public record UserClientRegisteredNotification : DomainEventNotificationBase<UserClientRegisteredDomainEvent>
{
    public UserClientRegisteredNotification(Guid notificationId, UserClientRegisteredDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
