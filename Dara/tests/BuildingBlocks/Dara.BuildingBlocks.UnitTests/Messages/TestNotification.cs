using Dara.BuildingBlocks.Application.Events;

namespace Dara.BuildingBlocks.UnitTests.Messages;

public record TestNotification : DomainEventNotificationBase<TestDomainEvent>
{
    public TestNotification(Guid notificationId, TestDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}
