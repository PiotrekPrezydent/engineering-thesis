using System.Text.Json;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Services;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.UnitTests.DataAccess;
using Dara.BuildingBlocks.UnitTests.Messages;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using static Dara.Testing.TestTime;

namespace Dara.BuildingBlocks.UnitTests;

public class InternalCommandsTests
{
    [Fact]
    public async Task FailingCommandIsRetriedUntilItSucceedsAndHasItsEffectOnce()
    {
        await using var module = new TestModule();
        module.Probe.FailFirst("flaky", 3);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(new EffectCommand("flaky"));
        await module.WaitUntilProcessedAsync("flaky");

        var command = await module.GetCommandAsync("flaky");
        Assert.Equal(1, await module.CountEffectsAsync("flaky"));
        Assert.Equal(3, command.Attempts);
        Assert.Contains("failure 3 of flaky", command.LastError);
    }

    // the table still says that the command is ready, and a command may call a paid model; the clock moves only with the test
    [Fact]
    public async Task CommandWhoseFailureWasNotRecordedWaitsForItsDelayAndHoldsItsKey()
    {
        var clock = new FakeTimeProvider(Now);
        var delay = TimeSpan.FromMinutes(1);
        var options = TestModule.FastOptions with
        {
            Retry = new RetryPolicy(delay, TimeSpan.FromMinutes(5)),
            // one at a time, so a later command starts after the failure of the first one is handled
            InternalCommandsParallelism = 1
        };
        await using var module = new TestModule(options, clock: clock);
        module.Probe.FailureRecordsLost = true;
        module.Probe.FailFirst("failed", 1);
        await module.StartAsync<InternalCommandsBackgroundWorker>();
        await module.EnqueueAsync(new OrderedEffectCommand("failed", "group:1"), new OrderedEffectCommand("next", "group:1"));
        await Eventually.WaitUntilAsync(() => module.Probe.Started.Contains("failed"), "the first attempt");

        // each of these makes the worker look at the queue again
        foreach (var name in new[] { "second", "third" })
        {
            await module.EnqueueAsync(new EffectCommand(name));
            await module.WaitUntilProcessedAsync(name);
        }

        Assert.Equal(["failed", "second", "third"], module.Probe.Started);

        clock.Advance(delay);
        await module.EnqueueAsync(new EffectCommand("fourth"));
        await module.WaitUntilProcessedAsync("next");
        Assert.Equal(["failed", "next"], module.Probe.Finished.Where(n => n is "failed" or "next"));
        Assert.Equal(Now + delay, (await module.GetCommandAsync("failed")).ProcessedDate);
    }

    [Fact]
    public async Task CommandWhoseFailuresWereNotRecordedIsStillTriedAgain()
    {
        await using var module = new TestModule();
        module.Probe.FailureRecordsLost = true;
        module.Probe.FailFirst("flaky", 3);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(new EffectCommand("flaky"));
        await module.WaitUntilProcessedAsync("flaky");

        Assert.Equal(4, module.Probe.Started.Count);
    }

    [Fact]
    public async Task ReadyCommandRunsBehindMoreWaitingOnesThanOneReadTakes()
    {
        var options = TestModule.FastOptions with
        {
            Retry = new RetryPolicy(TimeSpan.FromHours(1), TimeSpan.FromHours(1)),
            InternalCommandsLookahead = 2
        };
        await using var module = new TestModule(options);
        module.Probe.FailFirst("failed", 1);
        await module.EnqueueAsync(new OrderedEffectCommand("failed", "group:1"), new OrderedEffectCommand("second", "group:1"),
            new OrderedEffectCommand("third", "group:1"), new EffectCommand("free"));

        await module.StartAsync<InternalCommandsBackgroundWorker>();
        await module.WaitUntilProcessedAsync("free");

        Assert.Equal(["failed", "free"], module.Probe.Started.Order());
    }

    [Fact]
    public async Task ProcessedCommandProcessedAgainHasNoSecondEffect()
    {
        await using var module = new TestModule();
        await module.EnqueueAsync(new EffectCommand("once"));
        var id = (await module.GetCommandAsync("once")).Id;

        for (var i = 0; i < 2; i++)
        {
            await using var scope = module.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IInternalCommandProcessor>().ProcessAsync(id, CancellationToken.None);
        }

        Assert.Equal(1, await module.CountEffectsAsync("once"));
        Assert.NotNull((await module.GetCommandAsync("once")).ProcessedDate);
    }

    [Fact]
    public async Task FailedAttemptSavesNothingButTheError()
    {
        await using var module = new TestModule(WithAttempts(1));
        module.Probe.FailFirst("broken", 1);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(new EffectCommand("broken"));
        await Eventually.WaitUntilAsync(async () => (await module.GetCommandAsync("broken")).LastError != null, "the error saved");

        var command = await module.GetCommandAsync("broken");
        Assert.Null(command.ProcessedDate);
        Assert.Equal(1, command.Attempts);
        Assert.Equal(0, await module.CountEffectsAsync("broken"));
    }

    [Fact]
    public async Task CommandsOfAKeyGoOnWhenTheFirstOneIsGivenUp()
    {
        await using var module = new TestModule(WithAttempts(2));
        module.Probe.FailFirst("hopeless", 10);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(new OrderedEffectCommand("hopeless", "group:1"), new OrderedEffectCommand("next", "group:1"));
        await module.WaitUntilProcessedAsync("next");

        var hopeless = await module.GetCommandAsync("hopeless");
        Assert.NotNull(hopeless.ParkedAt);
        Assert.Null(hopeless.ProcessedDate);
        Assert.Equal(["hopeless", "hopeless", "next"], module.Probe.Started);
    }

    [Theory]
    [InlineData("NoSuchCommand", "{}")]
    [InlineData(nameof(EffectCommand), "{")]
    public async Task CommandThatCannotBeReadIsGivenUpAtOnce(string type, string data)
    {
        await using var module = new TestModule();
        var id = Guid.NewGuid();
        await module.SaveAsync(new InternalCommand(id, DateTime.UtcNow, DateTime.UtcNow, type, data, null, null, null));

        await module.StartAsync<InternalCommandsBackgroundWorker>();
        await Eventually.WaitUntilAsync(async () => (await ReadAsync()).Attempts > 0, "the unreadable command tried");

        Assert.NotNull((await ReadAsync()).ParkedAt);

        Task<InternalCommand> ReadAsync() => module.ReadAsync(db => db.InternalCommands.AsNoTracking().SingleAsync(c => c.Id == id));
    }

    [Fact]
    public async Task CommandWithoutChangesIsDoneToo()
    {
        await using var module = new TestModule();
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(new NoEffectCommand("nothing"));

        await module.WaitUntilProcessedAsync("nothing");
    }

    [Fact]
    public async Task StopWaitsForTheRunningCommandAndStartsNoOther()
    {
        await using var module = new TestModule();
        module.Probe.Hold("running");
        await module.StartAsync<InternalCommandsBackgroundWorker>();
        await module.EnqueueAsync(new OrderedEffectCommand("running", "group:1"), new OrderedEffectCommand("next", "group:1"));
        await Eventually.WaitUntilAsync(() => module.Probe.Started.Contains("running"), "the command started");

        var stopping = module.GetRequiredService<InternalCommandsBackgroundWorker>().StopAsync(CancellationToken.None);

        // a worker with nothing to do is long stopped, the one with the command still waits for it
        await using (var idle = new TestModule())
        {
            await idle.StartAsync<InternalCommandsBackgroundWorker>();
            await idle.GetRequiredService<InternalCommandsBackgroundWorker>().StopAsync(CancellationToken.None);
        }

        Assert.False(stopping.IsCompleted);
        module.Probe.Release("running");
        await stopping;

        Assert.NotNull((await module.GetCommandAsync("running")).ProcessedDate);
        Assert.Equal(["running"], module.Probe.Started);
    }

    [Fact]
    public async Task LongCommandDoesNotHoldBackTheNextOne()
    {
        await using var module = new TestModule();
        module.Probe.Hold("long");
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(new EffectCommand("long"), new EffectCommand("short"));
        await module.WaitUntilProcessedAsync("short");

        Assert.Null((await module.GetCommandAsync("long")).ProcessedDate);

        module.Probe.Release("long");
        await module.WaitUntilProcessedAsync("long");
    }

    [Fact]
    public async Task CommandsOfOneKeyRunInOrderEvenWhenTheFirstIsRetried()
    {
        await using var module = new TestModule();
        module.Probe.FailFirst("first", 2);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(
            new OrderedEffectCommand("first", "group:1"),
            new OrderedEffectCommand("second", "group:1"),
            new OrderedEffectCommand("other", "group:2"));
        await module.WaitUntilProcessedAsync("second");
        await module.WaitUntilProcessedAsync("other");

        var started = module.Probe.Started.ToList();
        Assert.True(started.LastIndexOf("first") < started.IndexOf("second"), string.Join(", ", started));
        Assert.Equal(["first", "second"], module.Probe.Finished.Where(n => n != "other"));
    }

    // every finished command makes room for one, never for more; the group only counts what runs, it has no limit
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ModuleRunsNoMoreCommandsAtOnceThanItsLimit(int limit)
    {
        await using var module = new TestModule(TestModule.FastOptions with { InternalCommandsParallelism = limit });
        string[] names = ["a", "b", "c", "d", "e", "f"];
        foreach (var name in names)
            module.Probe.Hold(name);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync([.. names.Select(n => new GroupedEffectCommand(n, "all"))]);
        for (var done = 0; done < names.Length; done++)
        {
            var started = Math.Min(done + limit, names.Length);
            await Eventually.WaitUntilAsync(() => module.Probe.Started.Count >= started, $"{started} commands started");
            module.Probe.Release(names[done]);
            await module.WaitUntilProcessedAsync(names[done]);
        }

        Assert.Equal(limit, module.Probe.MaxRunningInGroup("all"));
    }

    [Fact]
    public async Task GroupRunsNoMoreCommandsAtOnceThanItsLimit()
    {
        var limits = new Dictionary<string, int> { ["plan-generation"] = 2 };
        await using var module = new TestModule(TestModule.FastOptions with { ConcurrencyLimits = limits });
        string[] names = ["a", "b", "c"];
        foreach (var name in names)
            module.Probe.Hold(name);
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        // the last command may run only after the worker passed over the third one of the group
        await module.EnqueueAsync([.. names.Select(n => new GroupedEffectCommand(n, "plan-generation")), new EffectCommand("outside")]);
        await module.WaitUntilProcessedAsync("outside");
        await Eventually.WaitUntilAsync(() => module.Probe.Started.Intersect(["a", "b"]).Count() == 2, "two commands of the group run at once");

        Assert.DoesNotContain("c", module.Probe.Started);

        module.Probe.ReleaseAll();
        foreach (var name in names)
            await module.WaitUntilProcessedAsync(name);

        Assert.Equal(2, module.Probe.MaxRunningInGroup("plan-generation"));
    }

    [Fact]
    public async Task QueuedCommandIsStoredOnlyWithTheSaveOfItsScope()
    {
        await using var module = new TestModule();

        await using (var scope = module.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IInternalCommandScheduler>().EnqueueAsync(new EffectCommand("unsaved"));
        }

        Assert.Equal(0, await module.ReadAsync(db => db.InternalCommands.CountAsync()));
    }

    [Fact]
    public async Task CommandWithAResultCannotBeQueued()
    {
        await using var module = new TestModule();
        await using var scope = module.CreateAsyncScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<IInternalCommandScheduler>();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.EnqueueAsync(new CommandWithResult("x")));
        await scope.ServiceProvider.GetRequiredService<TestDbContext>().SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Contains(nameof(CommandWithResult), error.Message);
        Assert.Equal(0, await module.ReadAsync(db => db.InternalCommands.CountAsync()));
    }

    [Fact]
    public async Task OrderingKeyAndGroupAreColumnsAndNotData()
    {
        await using var module = new TestModule();

        await module.EnqueueAsync(new OrderedEffectCommand("keyed", "member:1"), new GroupedEffectCommand("grouped", "plan-generation"));

        var keyed = await module.GetCommandAsync("keyed");
        var grouped = await module.GetCommandAsync("grouped");
        Assert.Equal("member:1", keyed.OrderingKey);
        Assert.Equal("plan-generation", grouped.ConcurrencyGroup);
        Assert.DoesNotContain("OrderingKey", keyed.Data);
        Assert.DoesNotContain("ConcurrencyGroup", grouped.Data);
    }

    // the clock stands still, so only the queue itself can tell the commands apart
    [Fact]
    public async Task CommandsQueuedAtTheSameMomentKeepTheirOrder()
    {
        await using var module = new TestModule(clock: new FakeTimeProvider(Now));
        var names = Enumerable.Range(1, 20).Select(i => $"command {i:00}").ToList();

        await module.EnqueueAsync([.. names.Select(n => new EffectCommand(n))]);

        var commands = await module.ReadAsync(db => db.InternalCommands.AsNoTracking().OrderBy(c => c.EnqueuedAt).ToListAsync());
        Assert.Equal(names, commands.Select(c => JsonSerializer.Deserialize<EffectCommand>(c.Data)!.Name));
        Assert.Equal(names.Count, commands.Select(c => c.EnqueuedAt).Distinct().Count());
    }

    // the order of the queue never goes back in a process, the time of a command does
    [Fact]
    public async Task CommandQueuedAfterTheClockWentBackDoesNotWaitForTheOldTime()
    {
        await using var ahead = new TestModule(clock: new FakeTimeProvider(DateTimeOffset.UtcNow.AddDays(1)));
        await ahead.EnqueueAsync(new EffectCommand("queued tomorrow"));
        await using var module = new TestModule(clock: new FakeTimeProvider(DateTimeOffset.UtcNow));
        await module.StartAsync<InternalCommandsBackgroundWorker>();

        await module.EnqueueAsync(new EffectCommand("queued now"));

        await module.WaitUntilProcessedAsync("queued now");
    }

    private static ModuleMessagingOptions WithAttempts(int maxAttempts) => TestModule.FastOptions with
    {
        Retry = new RetryPolicy(TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(100), maxAttempts)
    };
}
