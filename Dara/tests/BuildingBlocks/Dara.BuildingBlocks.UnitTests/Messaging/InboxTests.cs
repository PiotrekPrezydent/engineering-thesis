using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.UnitTests.Messages;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.UnitTests.Messaging;

public class InboxTests : StoredMessagesTests<InboxMessage>
{
    protected override InboxMessage NewMessage(Guid id, DateTime occurredOn, string type, string content) => new(id, occurredOn, type, content, null);

    protected override InboxMessage NewMessage(Guid id, DateTime occurredOn, string name) =>
        NewMessage(id, occurredOn, nameof(TestIntegrationEvent), JsonSerializer.Serialize(new TestIntegrationEvent(id, occurredOn, name)));

    protected override Task StartWorkerAsync(TestModule module) => module.StartAsync<EventMessageWorker<InboxMessage>>();

    [Fact]
    public async Task EventThatComesTwiceIsKeptOnce()
    {
        await using var module = NewModule();
        var bus = new InMemoryEventBus();
        bus.Subscribe(new InboxWriterIntegrationEventHandler<TestIntegrationEvent>(module));
        var integrationEvent = new TestIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, "twice");

        await bus.PublishAsync(integrationEvent);
        await bus.PublishAsync(integrationEvent);

        Assert.Equal(1, await module.ReadAsync(db => db.InboxMessages.CountAsync()));
    }

    // the worker sleeps after the first event, so the second one has to wake it
    [Fact]
    public async Task EveryPublishedEventIsHandledAtOnce()
    {
        await using var module = NewModule();
        var bus = new InMemoryEventBus();
        bus.Subscribe(new InboxWriterIntegrationEventHandler<TestIntegrationEvent>(module));
        await StartWorkerAsync(module);

        foreach (var name in new[] { "first", "second" })
        {
            var integrationEvent = new TestIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, name);
            await bus.PublishAsync(integrationEvent);
            await WaitUntilHandledAsync(module, integrationEvent.EventId);
        }

        Assert.Equal(["message first", "message second"], module.Probe.Finished);
    }
}
