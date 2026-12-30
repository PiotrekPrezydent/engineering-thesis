using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.UnitTests.Messages;
using Dara.Testing;
using Microsoft.Extensions.Time.Testing;
using static Dara.Testing.TestTime;

namespace Dara.BuildingBlocks.UnitTests.Messaging;

public class OutboxTests : StoredMessagesTests<OutboxMessage>
{
    protected override OutboxMessage NewMessage(Guid id, DateTime occurredOn, string type, string content) => new(id, occurredOn, type, content, null);

    protected override OutboxMessage NewMessage(Guid id, DateTime occurredOn, string name) =>
        NewMessage(id, occurredOn, nameof(TestNotification), JsonSerializer.Serialize(new TestNotification(id, new TestDomainEvent(name))));

    protected override Task StartWorkerAsync(TestModule module) => module.StartAsync<EventMessageWorker<OutboxMessage>>();

    // the events of one save may have the same time; the database numbers their messages
    [Fact]
    public async Task MessagesOfOneMomentLeaveInTheOrderOfTheirNumbers()
    {
        await using var module = NewModule(new FakeTimeProvider(Now));
        var last = Guid.NewGuid();
        await StoreWithNumberAsync(module, NewMessage(last, Now, "third"), 3);
        await StoreWithNumberAsync(module, NewMessage(Guid.NewGuid(), Now, "first"), 1);
        await StoreWithNumberAsync(module, NewMessage(Guid.NewGuid(), Now, "second"), 2);

        await StartWorkerAsync(module);
        await WaitUntilHandledAsync(module, last);

        Assert.Equal(["message first", "message second", "message third"], module.Probe.Finished);
    }

    // the inboxes know an event by its id
    [Fact]
    public void EventKeepsItsIdOnARetryAndNoOtherEventGetsIt()
    {
        var notificationId = Guid.NewGuid();
        TestNotification Read() => new(notificationId, new TestDomainEvent("sent"));
        var notification = Read();

        var id = notification.EventIdOf<FirstIntegrationEvent>();

        Assert.Equal(id, Read().EventIdOf<FirstIntegrationEvent>());
        Assert.NotEqual(id, notification.EventIdOf<SecondIntegrationEvent>());
        Assert.NotEqual(id, new TestNotification(Guid.NewGuid(), new TestDomainEvent("sent")).EventIdOf<FirstIntegrationEvent>());
        Assert.Throws<InvalidOperationException>(() => notification.EventIdOf<FirstIntegrationEvent>());
    }

    private record FirstIntegrationEvent() : IntegrationEventBase(Guid.NewGuid(), Now);

    private record SecondIntegrationEvent() : IntegrationEventBase(Guid.NewGuid(), Now);

    [Fact]
    public async Task LongCommandDoesNotHoldBackTheOutbox()
    {
        await using var module = NewModule();
        module.Probe.Hold("long");
        await StartWorkerAsync(module);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await StoreAsync(module, NewMessage(Guid.NewGuid(), DateTime.UtcNow, "long"));
        await Eventually.WaitUntilAsync(() => module.Probe.Started.Contains("long"), "long command started");

        await StoreAsync(module, NewMessage(Guid.NewGuid(), DateTime.UtcNow, "next"));
        await Eventually.WaitUntilAsync(() => module.Probe.Finished.Contains("next"), "next command finished");

        Assert.Null((await module.GetCommandAsync("long")).ProcessedDate);

        module.Probe.Release("long");
        await module.WaitUntilProcessedAsync("long");
    }

    private static Task StoreWithNumberAsync(TestModule module, OutboxMessage message, long number) => module.ReadAsync(db =>
    {
        db.Add(message).Property(m => m.Sequence).CurrentValue = number;
        return db.SaveChangesAsync();
    });
}
