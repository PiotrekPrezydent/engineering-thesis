using System.Text.Json;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.UnitTests.DataAccess;
using Dara.BuildingBlocks.UnitTests.Messages;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using static Dara.Testing.TestTime;

namespace Dara.BuildingBlocks.UnitTests;

public class UnitOfWorkTests
{
    // the module may have another clock than the system
    [Fact]
    public async Task EventsLeaveWithTheTimeOfTheModuleInTheOrderTheyWereRaised()
    {
        await using var module = new TestModule(clock: new FakeTimeProvider(Now));
        var aggregate = new TestAggregate();
        var names = Enumerable.Range(1, 20).Select(i => $"event {i}").ToList();
        names.ForEach(name => aggregate.Raise(new TestDomainEvent(name)));

        await CommitAsync(module, aggregate);

        var messages = await module.ReadAsync(db => db.OutboxMessages.AsNoTracking().OrderBy(m => m.OccurredOn).ToListAsync());
        var events = messages.Select(m => JsonSerializer.Deserialize<TestNotification>(m.Content)!.DomainEvent).ToList();
        Assert.Equal(names, events.Select(e => e.Name));
        Assert.Equal(messages.Select(m => m.OccurredOn), events.Select(e => e.OccurredOn));
        Assert.All(events, e => Assert.InRange(e.OccurredOn, Now, Now.AddMilliseconds(1)));
        // two events of one moment could not be put in order by their reader
        Assert.Distinct(events.Select(e => e.OccurredOn));
    }

    [Fact]
    public async Task EventWithoutAMessageStaysInTheModule()
    {
        await using var module = new TestModule();
        var aggregate = NewAggregate("sent");
        aggregate.Raise(new SilentDomainEvent());

        await CommitAsync(module, aggregate);

        Assert.Equal(["sent"], await ReadEventsAsync(module));
    }

    // two saves in one scope, as in a command that calls another one
    [Fact]
    public async Task EventLeavesOnce()
    {
        await using var module = new TestModule();
        await using var scope = module.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        scope.ServiceProvider.GetRequiredService<TestDbContext>().Add(NewAggregate("once"));

        await unitOfWork.CommitAsync();
        await unitOfWork.CommitAsync();

        Assert.Equal(["once"], await ReadEventsAsync(module));
    }

    // the worker sleeps after the first save, so the second one has to wake it
    // a worker still busy with an event may see the next one without a signal, but not every time
    [Fact]
    public async Task EverySaveWithAnEventWakesTheOutbox()
    {
        await using var module = new TestModule();
        await module.StartAsync<EventMessageWorker<OutboxMessage>>();

        for (var saves = 1; saves <= 10; saves++)
        {
            await CommitAsync(module, NewAggregate("event"));
            await Eventually.WaitUntilAsync(async () => await module.ReadAsync(db => db.OutboxMessages.CountAsync(m => m.ProcessedDate != null)) == saves,
                $"event {saves} left the outbox");
        }
    }

    private static TestAggregate NewAggregate(string eventName)
    {
        var aggregate = new TestAggregate();
        aggregate.Raise(new TestDomainEvent(eventName));
        return aggregate;
    }

    private static async Task CommitAsync(TestModule module, TestAggregate aggregate)
    {
        await using var scope = module.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TestDbContext>().Add(aggregate);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
    }

    private static async Task<IEnumerable<string>> ReadEventsAsync(TestModule module)
    {
        var contents = await module.ReadAsync(db => db.OutboxMessages.Select(m => m.Content).ToListAsync());
        return contents.Select(c => JsonSerializer.Deserialize<TestNotification>(c)!.DomainEvent.Name).Order();
    }

    private record SilentDomainEvent : DomainEventBase;
}
