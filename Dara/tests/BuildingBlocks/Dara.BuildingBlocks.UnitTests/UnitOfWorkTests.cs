using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.UnitTests.DataAccess;
using Dara.BuildingBlocks.UnitTests.Messages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
        await using var module = new TestModule(configure: services =>
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(Now))));
        var system = TimeProvider.System.GetUtcNow().UtcDateTime;
        var aggregate = new TestAggregate();
        aggregate.Raise(new TestDomainEvent("later") { OccurredOn = system.AddMinutes(-1) });
        aggregate.Raise(new TestDomainEvent("earlier") { OccurredOn = system.AddMinutes(-2) });

        await using (var scope = module.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TestDbContext>().Add(aggregate);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        }

        var messages = await module.ReadAsync(db => db.OutboxMessages.AsNoTracking().OrderBy(m => m.OccurredOn).ToListAsync());
        var events = messages.Select(m => JsonSerializer.Deserialize<TestNotification>(m.Content)!.DomainEvent).ToList();
        Assert.Equal(["earlier", "later"], events.Select(e => e.Name));
        Assert.Equal(messages.Select(m => m.OccurredOn), events.Select(e => e.OccurredOn));
        // the save comes a moment after the event
        Assert.InRange(events[0].OccurredOn, Now.AddMinutes(-3), Now.AddMinutes(-2));
        Assert.Equal(TimeSpan.FromMinutes(1), events[1].OccurredOn - events[0].OccurredOn);
    }
}
