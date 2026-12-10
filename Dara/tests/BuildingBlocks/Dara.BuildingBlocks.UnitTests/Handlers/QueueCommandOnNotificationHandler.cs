using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.UnitTests.Messages;

namespace Dara.BuildingBlocks.UnitTests.Handlers;

// the first handler of the notification, queues a command
public class QueueCommandOnNotificationHandler : IDomainEventNotificationHandler<TestNotification>
{
    private readonly IInternalCommandScheduler _scheduler;

    public QueueCommandOnNotificationHandler(IInternalCommandScheduler scheduler)
    {
        _scheduler = scheduler;
    }

    public Task HandleAsync(TestNotification notification) => _scheduler.EnqueueAsync(new EffectCommand(notification.DomainEvent.Name));
}
