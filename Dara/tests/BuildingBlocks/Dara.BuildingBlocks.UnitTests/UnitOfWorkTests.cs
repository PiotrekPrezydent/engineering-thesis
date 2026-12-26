using System.Text.Json;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Services;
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
    // an event is raised with the time of the system, the module may have another clock: the message that leaves it carries the time of
    // the module, and two events of one save stay as far apart as they were raised
    [Fact]
    public async Task EventsLeaveWithTheTimeOfTheModuleInTheOrderTheyWereRaised()
    {
        await using var module = new TestModule(clock: new FakeTimeProvider(Now));
        var system = TimeProvider.System.GetUtcNow().UtcDateTime;
        var aggregate = new TestAggregate();
        aggregate.Raise(new TestDomainEvent("later") { OccurredOn = system.AddMinutes(-1) });
        aggregate.Raise(new TestDomainEvent("earlier") { OccurredOn = system.AddMinutes(-2) });

        await CommitAsync(module, aggregate);

        var messages = await module.ReadAsync(db => db.OutboxMessages.AsNoTracking().OrderBy(m => m.OccurredOn).ToListAsync());
        var events = messages.Select(m => JsonSerializer.Deserialize<TestNotification>(m.Content)!.DomainEvent).ToList();
        Assert.Equal(["earlier", "later"], events.Select(e => e.Name));
        Assert.Equal(messages.Select(m => m.OccurredOn), events.Select(e => e.OccurredOn));
        // the save comes a moment after the event
        Assert.InRange(events[0].OccurredOn, Now.AddMinutes(-3), Now.AddMinutes(-2));
        Assert.Equal(TimeSpan.FromMinutes(1), events[1].OccurredOn - events[0].OccurredOn);
    }

    [Fact]
    public async Task EventRaisedByAHandlerOfAnEventIsSavedWithItsChanges()
    {
        await using var module = NewModuleWithCountdown();

        await CommitAsync(module, NewAggregate("2"));

        Assert.Equal(["0", "1", "2"], await ReadEventsAsync(module));
        Assert.Equal(3, await module.ReadAsync(db => db.Aggregates.CountAsync()));
    }

    // handlers that raise events for ever would never let the save finish
    [Fact]
    public async Task HandlersThatKeepRaisingEventsAreStoppedAndNothingIsSaved()
    {
        await using var module = NewModuleWithCountdown();

        await Assert.ThrowsAsync<InvalidOperationException>(() => CommitAsync(module, NewAggregate("1000")));

        Assert.Empty(await ReadEventsAsync(module));
        Assert.Equal(0, await module.ReadAsync(db => db.Aggregates.CountAsync()));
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
        await module.StartAsync<OutboxBackgroundWorker>();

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

    private static TestModule NewModuleWithCountdown() =>
        new(configure: services => services.AddScoped<IDomainEventHandler<TestDomainEvent>, CountdownHandler>());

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

    // an event with a number makes one more aggregate, whose event has the number before it
    private class CountdownHandler(TestDbContext context) : IDomainEventHandler<TestDomainEvent>
    {
        public Task HandleAsync(TestDomainEvent domainEvent)
        {
            if (int.Parse(domainEvent.Name) is > 0 and var number)
                context.Add(NewAggregate($"{number - 1}"));

            return Task.CompletedTask;
        }
    }

    private record SilentDomainEvent : DomainEventBase;
}
