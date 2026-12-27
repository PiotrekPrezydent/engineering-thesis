using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.UnitTests.Handlers;
using Dara.BuildingBlocks.UnitTests.Messages;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using static Dara.Testing.TestTime;

namespace Dara.BuildingBlocks.UnitTests.Messaging;

// what the outbox and the inbox have in common; the handler of a message queues a command with the name of the message
public abstract class StoredMessagesTests<TMessage> where TMessage : RetryableMessage
{
    protected abstract TMessage NewMessage(Guid id, DateTime occurredOn, string type, string content);

    // a message the module can read
    protected abstract TMessage NewMessage(Guid id, DateTime occurredOn, string name);

    protected abstract Task StartWorkerAsync(TestModule module);

    protected static TestModule NewModule(TimeProvider? clock = null, RetryPolicy? retry = null, int? batchSize = null)
    {
        var options = TestModule.FastOptions;
        if (retry != null)
            options.Retry = retry;
        if (batchSize != null)
            options.BatchSize = batchSize.Value;

        return new TestModule(options, services =>
        {
            services.AddScoped<IDomainEventNotificationHandler<TestNotification>, TestMessageHandler>();
            services.AddScoped<IIntegrationEventHandler<TestIntegrationEvent>, TestMessageHandler>();
        }, clock);
    }

    protected static async Task StoreAsync(TestModule module, TMessage message)
    {
        await module.SaveAsync(message);
        module.GetRequiredService<QueueSignal<TMessage>>().Notify();
    }

    protected static async Task<TMessage> GetAsync(TestModule module, Guid id) =>
        await module.ReadAsync(async db => await db.FindAsync<TMessage>(id)) ?? throw new InvalidOperationException($"no message {id}");

    protected static async Task<TMessage> WaitForAsync(TestModule module, Guid id, Func<TMessage, bool> condition, string description)
    {
        await Eventually.WaitUntilAsync(async () => condition(await GetAsync(module, id)), description);
        return await GetAsync(module, id);
    }

    protected static Task<TMessage> WaitUntilHandledAsync(TestModule module, Guid id) =>
        WaitForAsync(module, id, m => m.ProcessedDate != null, "the message handled");

    [Fact]
    public async Task MessageTriedAgainQueuesItsCommandExactlyOnce()
    {
        await using var module = NewModule();
        module.Probe.FailFirst("message lamp", 2);
        await StartWorkerAsync(module);
        await module.StartAsync<InternalCommandsBackgroundWorker>();
        var id = Guid.NewGuid();

        await StoreAsync(module, NewMessage(id, DateTime.UtcNow, "lamp"));
        var message = await WaitUntilHandledAsync(module, id);
        await module.WaitUntilProcessedAsync("lamp");

        Assert.Equal(2, message.Attempts);
        Assert.Contains("failure 2 of message lamp", message.LastError);
        Assert.Equal(1, await module.ReadAsync(db => db.InternalCommands.CountAsync()));
        Assert.Equal(1, await module.CountEffectsAsync("lamp"));
    }

    [Fact]
    public async Task MessagesAreHandledInTheOrderOfTheirEvents()
    {
        await using var module = NewModule(new FakeTimeProvider(Now));
        var last = Guid.NewGuid();
        await module.SaveAsync(NewMessage(last, Now, "third"));
        await module.SaveAsync(NewMessage(Guid.NewGuid(), Now.AddMinutes(-2), "first"));
        await module.SaveAsync(NewMessage(Guid.NewGuid(), Now.AddMinutes(-1), "second"));

        await StartWorkerAsync(module);
        await WaitUntilHandledAsync(module, last);

        Assert.Equal(["message first", "message second", "message third"], module.Probe.Finished);
    }

    // the messages are stored before the start and nothing wakes the worker, so it has to look again itself
    [Fact]
    public async Task FullBatchIsFollowedAtOnceByTheNextOne()
    {
        await using var module = NewModule(batchSize: 2);
        var last = Guid.NewGuid();
        await module.SaveAsync(
            NewMessage(Guid.NewGuid(), Now.AddMinutes(-2), "first"),
            NewMessage(Guid.NewGuid(), Now.AddMinutes(-1), "second"),
            NewMessage(last, Now, "third"));

        await StartWorkerAsync(module);
        await WaitUntilHandledAsync(module, last);

        Assert.Equal(["message first", "message second", "message third"], module.Probe.Finished);
    }

    // the clock moves only when the test moves it; the second and the third message make the worker look at the queue
    [Fact]
    public async Task FailedMessageHoldsBackNoOtherAndIsTriedAgainExactlyAfterItsDelay()
    {
        var clock = new FakeTimeProvider(Now);
        var delay = TimeSpan.FromMinutes(1);
        await using var module = NewModule(clock, new RetryPolicy(delay, TimeSpan.FromMinutes(5)));
        module.Probe.FailFirst("message failed", 1);
        await StartWorkerAsync(module);
        Guid failed = Guid.NewGuid(), second = Guid.NewGuid(), third = Guid.NewGuid();
        await StoreAsync(module, NewMessage(failed, Now, "failed"));
        await WaitForAsync(module, failed, m => m.Attempts == 1, "the first attempt failed");

        clock.Advance(delay - TimeSpan.FromTicks(1));
        await StoreAsync(module, NewMessage(second, Now.AddSeconds(1), "second"));
        await WaitUntilHandledAsync(module, second);
        Assert.Null((await GetAsync(module, failed)).ProcessedDate);

        clock.Advance(TimeSpan.FromTicks(1));
        await StoreAsync(module, NewMessage(third, Now.AddSeconds(2), "third"));
        await WaitUntilHandledAsync(module, third);
        Assert.Equal(Now + delay, (await GetAsync(module, failed)).ProcessedDate);
    }

    // the table still says that the message is ready, and one message fills a batch; the other messages make the worker look again
    [Fact]
    public async Task MessageWhoseFailureWasNotRecordedWaitsForItsDelayToo()
    {
        var clock = new FakeTimeProvider(Now);
        var delay = TimeSpan.FromMinutes(1);
        await using var module = NewModule(clock, new RetryPolicy(delay, TimeSpan.FromMinutes(5)), batchSize: 1);
        module.Probe.FailureRecordsLost = true;
        module.Probe.FailFirst("message failed", 1);
        await StartWorkerAsync(module);
        Guid failed = Guid.NewGuid(), second = Guid.NewGuid(), third = Guid.NewGuid();
        await StoreAsync(module, NewMessage(failed, Now, "failed"));
        await Eventually.WaitUntilAsync(() => module.Probe.Started.Contains("message failed"), "the first attempt");

        await StoreAsync(module, NewMessage(second, Now, "second"));
        await WaitUntilHandledAsync(module, second);
        Assert.Equal(["message failed", "message second"], module.Probe.Started);

        clock.Advance(delay);
        await StoreAsync(module, NewMessage(third, Now.AddSeconds(2), "third"));
        await WaitUntilHandledAsync(module, third);
        Assert.Equal(Now + delay, (await GetAsync(module, failed)).ProcessedDate);
    }

    // nothing wakes the worker but the time of the attempt it remembers
    [Fact]
    public async Task MessageWhoseFailuresWereNotRecordedIsStillTriedAgain()
    {
        await using var module = NewModule();
        module.Probe.FailureRecordsLost = true;
        module.Probe.FailFirst("message lamp", 3);
        await StartWorkerAsync(module);
        var id = Guid.NewGuid();

        await StoreAsync(module, NewMessage(id, DateTime.UtcNow, "lamp"));

        Assert.Equal(0, (await WaitUntilHandledAsync(module, id)).Attempts);
        Assert.Equal(4, module.Probe.Started.Count);
    }

    [Theory]
    [InlineData("NoSuchType", "{}")]
    [InlineData(null, "{")]
    [InlineData(null, "null")]
    public async Task MessageThatCannotBeReadIsGivenUpAtOnce(string? type, string content)
    {
        await using var module = NewModule(new FakeTimeProvider(Now));
        await StartWorkerAsync(module);
        Guid unreadable = Guid.NewGuid(), next = Guid.NewGuid();
        var knownType = typeof(TMessage).GetProperty("Type")!.GetValue(NewMessage(Guid.NewGuid(), Now, "readable")) as string;

        await StoreAsync(module, NewMessage(unreadable, Now, type ?? knownType!, content));
        await StoreAsync(module, NewMessage(next, Now.AddSeconds(-1), "next"));
        await WaitUntilHandledAsync(module, next);
        var message = await WaitForAsync(module, unreadable, m => m.Attempts > 0, "the unreadable message tried");

        Assert.Equal(Now, message.ParkedAt);
        Assert.Null(message.ProcessedDate);
    }

    // one message in a batch: a message given up that still came with the batches would hold back every later one
    [Fact]
    public async Task MessageIsGivenUpAfterItsLastAttemptAndHoldsBackNoOther()
    {
        await using var module = NewModule(retry: new RetryPolicy(TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10), 3), batchSize: 1);
        module.Probe.FailFirst("message hopeless", 10);
        await StartWorkerAsync(module);
        Guid hopeless = Guid.NewGuid(), next = Guid.NewGuid();

        await StoreAsync(module, NewMessage(hopeless, DateTime.UtcNow, "hopeless"));
        var message = await WaitForAsync(module, hopeless, m => m.ParkedAt != null, "the message given up");
        await StoreAsync(module, NewMessage(next, DateTime.UtcNow, "next"));
        await WaitUntilHandledAsync(module, next);

        Assert.Equal(3, message.Attempts);
        Assert.Null(message.ProcessedDate);
        Assert.Equal(["message hopeless", "message hopeless", "message hopeless", "message next"], module.Probe.Started);
        Assert.Equal(1, await module.ReadAsync(db => db.InternalCommands.CountAsync()));
    }
}
