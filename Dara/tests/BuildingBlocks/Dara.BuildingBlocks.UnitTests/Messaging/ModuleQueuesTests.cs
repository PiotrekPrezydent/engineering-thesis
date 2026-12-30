using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Time.Testing;
using static Dara.Testing.TestTime;

namespace Dara.BuildingBlocks.UnitTests.Messaging;

// the state of the background work that the server reports to its operator
public class ModuleQueuesTests
{
    private static OutboxMessage Outbox(int minutesAgo) => new(Guid.NewGuid(), Now.AddMinutes(-minutesAgo), "Sent", "{}", null);
    private static InboxMessage Inbox(int minutesAgo) => new(Guid.NewGuid(), Now.AddMinutes(-minutesAgo), "Received", "{}", null);
    private static InternalCommand Command(int minutesAgo) => new(Guid.NewGuid(), Now, Now.AddMinutes(-minutesAgo), "Command", "{}", null, null, null);

    private static T Processed<T>(T message) where T : RetryableMessage
    {
        message.MarkProcessed(Now);
        return message;
    }

    private static T GivenUp<T>(T message) where T : RetryableMessage
    {
        message.RecordFailure(new PermanentFailureException("no use"), Now, TestModule.FastOptions.Retry);
        return message;
    }

    private static TestModule NewModule() => new(clock: new FakeTimeProvider(Now));

    private static Task<HealthCheckResult> CheckAsync(TestModule module) =>
        new ModuleQueuesHealthCheck(module, new ModuleQueuesHealthOptions { MaxPendingAge = TimeSpan.FromMinutes(10) })
            .CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task AllThreeQueuesAreCounted()
    {
        await using var module = NewModule();
        await module.SaveAsync(
            Outbox(1), Processed(Outbox(60)), GivenUp(Outbox(60)),
            Inbox(3), Inbox(2), Processed(Inbox(60)), GivenUp(Inbox(60)),
            Command(2), Command(1), Command(1), Processed(Command(60)), GivenUp(Command(60)));

        var queues = await module.ReadQueuesAsync(TestContext.Current.CancellationToken);

        Assert.Equal((6, 3), (queues.Pending, queues.Parked));
        Assert.Equal(TimeSpan.FromMinutes(3), queues.OldestPendingAge);
    }

    [Fact]
    public async Task ProcessedMessagesLeaveTheQueuesEmpty()
    {
        await using var module = NewModule();
        await module.SaveAsync(Processed(Outbox(60)), Processed(Inbox(60)), Processed(Command(60)));

        var queues = await module.ReadQueuesAsync(TestContext.Current.CancellationToken);

        Assert.True(queues.IsEmpty);
        Assert.Null(queues.OldestPendingAge);
        Assert.Equal(HealthStatus.Healthy, (await CheckAsync(module)).Status);
    }

    [Theory]
    [InlineData(10, HealthStatus.Healthy)]
    [InlineData(11, HealthStatus.Degraded)]
    public async Task MessageThatWaitsTooLongIsReported(int minutes, HealthStatus expected)
    {
        await using var module = NewModule();
        await module.SaveAsync(Command(minutes));

        Assert.Equal(expected, (await CheckAsync(module)).Status);
    }

    // the messages that only wait are not named
    [Theory]
    [InlineData("outbox Sent")]
    [InlineData("inbox Received")]
    [InlineData("internal command Command")]
    public async Task MessageGivenUpIsReportedWithItsType(string expected)
    {
        await using var module = NewModule();
        RetryableMessage givenUp = expected switch
        {
            "outbox Sent" => GivenUp(Outbox(1)),
            "inbox Received" => GivenUp(Inbox(1)),
            _ => GivenUp(Command(1))
        };
        await module.SaveAsync(givenUp, Outbox(1), Inbox(1), Command(1));

        var health = await CheckAsync(module);

        Assert.Equal(HealthStatus.Degraded, health.Status);
        Assert.Equal((1, expected), (health.Data["parked"], health.Data["failed"]));
    }
}
