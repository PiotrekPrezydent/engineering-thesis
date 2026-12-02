using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.CreateNewGroup;

public record NewGroupCreatedNotification : DomainEventNotificationBase<NewGroupCreatedDomainEvent>
{
    public NewGroupCreatedNotification(Guid notificationId, NewGroupCreatedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}