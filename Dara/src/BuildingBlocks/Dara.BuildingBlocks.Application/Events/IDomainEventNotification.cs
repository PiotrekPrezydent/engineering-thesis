namespace Dara.BuildingBlocks.Application.Events;

public interface IDomainEventNotification
{
    Guid NotificationId { get; }
}
