using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Domain.Clients.Events;

namespace Dara.Modules.Identity.Application.RegisterUser;

public record PanelClientCreatedNotification : DomainEventNotificationBase<PanelClientCreatedDomainEvent>
{
    public PanelClientCreatedNotification(Guid notificationId, PanelClientCreatedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
