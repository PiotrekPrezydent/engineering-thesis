using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.UnitTests.Messages;

namespace Dara.BuildingBlocks.UnitTests.Handlers;

// the second handler of the notification, fails while the Probe says so
public class FlakyNotificationHandler : IDomainEventNotificationHandler<TestNotification>
{
    private readonly Probe _probe;

    public FlakyNotificationHandler(Probe probe)
    {
        _probe = probe;
    }

    public Task HandleAsync(TestNotification notification)
    {
        _probe.ThrowIfFailing("notification:" + notification.DomainEvent.Name);
        return Task.CompletedTask;
    }
}
