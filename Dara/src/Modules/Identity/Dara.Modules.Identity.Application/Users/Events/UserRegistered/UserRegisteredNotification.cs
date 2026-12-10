using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Users.Events;

namespace Dara.Modules.Identity.Application.Users.Events.UserRegistered;

public record UserRegisteredNotification : DomainEventNotificationBase<UserRegisteredDomainEvent>
{
    public UserRegisteredNotification(Guid notificationId, UserRegisteredDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
