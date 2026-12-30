using System.Collections.Concurrent;
using System.Diagnostics;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Configuration.Logging;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.UnitTests.DataAccess;
using Dara.BuildingBlocks.UnitTests.Handlers;
using Dara.BuildingBlocks.UnitTests.Messages;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.UnitTests.Messaging;

// the operator goes from a request to everything it caused with one trace id
public class MessageTraceTests
{
    [Fact]
    public async Task EventOfARequestAndTheCommandItQueuesKeepTheTraceOfTheRequest()
    {
        await using var module = NewModule();
        await module.StartAsync<EventMessageWorker<OutboxMessage>>();
        var aggregate = new TestAggregate();
        aggregate.Raise(new TestDomainEvent("lamp"));

        var traceId = await InRequestAsync(async () =>
        {
            await using var scope = module.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TestDbContext>().Add(aggregate);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        });
        await Eventually.WaitUntilAsync(async () => await module.ReadAsync(db => db.InternalCommands.AnyAsync()), "the command queued");

        var message = await module.ReadAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync());
        Assert.Equal(traceId, TraceIdOf(message.TraceParent));
        Assert.Equal(traceId, TraceIdOf((await module.GetCommandAsync("lamp")).TraceParent));
    }

    [Fact]
    public async Task EventFromAnotherModuleAndTheCommandItQueuesKeepTheTraceOfTheRequest()
    {
        await using var module = NewModule();
        await module.StartAsync<EventMessageWorker<InboxMessage>>();
        var bus = new InMemoryEventBus();
        bus.Subscribe(new InboxWriterIntegrationEventHandler<TestIntegrationEvent>(module));

        var traceId = await InRequestAsync(() => bus.PublishAsync(new TestIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, "lamp")));
        await Eventually.WaitUntilAsync(async () => await module.ReadAsync(db => db.InternalCommands.AnyAsync()), "the command queued");

        var message = await module.ReadAsync(db => db.InboxMessages.AsNoTracking().SingleAsync());
        Assert.Equal(traceId, TraceIdOf(message.TraceParent));
        Assert.Equal(traceId, TraceIdOf((await module.GetCommandAsync("lamp")).TraceParent));
    }

    [Fact]
    public async Task LogEntryHasTheTraceOfItsRequest()
    {
        var entries = new ConcurrentQueue<ModuleLogEntry>();
        var logger = new ModuleLogger("category", entries, () => { });

        logger.LogInformation("outside");
        var traceId = await InRequestAsync(() =>
        {
            logger.LogInformation("inside");
            return Task.CompletedTask;
        });

        Assert.Equal([("outside", null), ("inside", traceId)], entries.Select(e => (e.Message, e.TraceId)));
    }

    private static async Task<string> InRequestAsync(Func<Task> act)
    {
        using var request = new Activity("request").Start();
        await act();
        return request.TraceId.ToString();
    }

    private static string TraceIdOf(string? traceParent) => ActivityContext.Parse(traceParent!, null).TraceId.ToString();

    private static TestModule NewModule() => new(configure: services =>
    {
        services.AddScoped<IDomainEventNotificationHandler<TestNotification>, TestMessageHandler>();
        services.AddScoped<IIntegrationEventHandler<TestIntegrationEvent>, TestMessageHandler>();
    });
}
