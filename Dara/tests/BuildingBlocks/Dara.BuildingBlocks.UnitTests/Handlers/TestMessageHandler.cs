using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.UnitTests.Messages;

namespace Dara.BuildingBlocks.UnitTests.Handlers;

// handles a message of the outbox and one of the inbox the same way: queues a command, then fails or waits as the Probe says for "message <name>"
public class TestMessageHandler : IDomainEventNotificationHandler<TestNotification>, IIntegrationEventHandler<TestIntegrationEvent>
{
    private readonly IInternalCommandScheduler _scheduler;
    private readonly Probe _probe;

    public TestMessageHandler(IInternalCommandScheduler scheduler, Probe probe)
    {
        _scheduler = scheduler;
        _probe = probe;
    }

    public Task HandleAsync(TestNotification notification) => HandleAsync(notification.DomainEvent.Name);

    public Task HandleAsync(TestIntegrationEvent integrationEvent) => HandleAsync(integrationEvent.Name);

    private async Task HandleAsync(string name)
    {
        await _scheduler.EnqueueAsync(new EffectCommand(name));
        await _probe.RunAsync("message " + name, null, () => Task.CompletedTask);
    }
}
