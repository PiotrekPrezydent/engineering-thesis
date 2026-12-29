using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Retention.Services;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Database.IntegrationTests.Groups;
using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.MigrationService.Queues;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Integration.Groups;
using Dara.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Dara.Database.IntegrationTests;

// the queues of a module in the tables of sql server
public class MessageQueueTests(LocalDbInstance server)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SavedChangeIsPublishedOnce()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var events = new PublishedEvents();
        events.Record<GroupCreatedIntegrationEvent>(module.EventBus);
        await module.StartWorkersAsync();
        var phone = Home.NewMember("Phone");
        var group = Group.Create(phone.Id, "Home", Now.UtcDateTime);

        await module.AddAsync(phone, group);
        await events.WaitForAsync<GroupCreatedIntegrationEvent>(e => e.GroupId == group.Id.Value, "the created group");
        await module.WaitForEmptyQueuesAsync();

        Assert.Equal([(group.Id.Value, "Home")], events.Of<GroupCreatedIntegrationEvent>().Select(e => (e.GroupId, e.Name)));
        Assert.Equal([["0"]], await module.Database.ReadAsync("SELECT COUNT(*) FROM OutboxMessages WHERE ProcessedDate IS NULL"));
    }

    // a publisher sends an event again when it does not know whether the first one arrived
    [Fact]
    public async Task RepeatedEventIsHandledOnce()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Authorization);
        await module.StartWorkersAsync();
        var change = new RelationChange(RelationChangeKind.Add, "plugin", Guid.NewGuid(), "reader", "user", Guid.NewGuid());
        var changed = new RelationTuplesChangedIntegrationEvent(Guid.NewGuid(), Now.UtcDateTime, sourceSequence: 1, [change]);

        await module.EventBus.PublishAsync(changed);
        await module.WaitForEmptyQueuesAsync();
        await module.EventBus.PublishAsync(changed);
        await module.WaitForEmptyQueuesAsync();

        Assert.Equal([["reader", change.SubjectId!.Value.ToString()]], await module.Database.ReadAsync("SELECT Relation, SubjectId FROM RelationTuples"));
        Assert.Equal([["1"]], await module.Database.ReadAsync("SELECT COUNT(*) FROM InboxMessages WHERE ProcessedDate IS NOT NULL"));
    }

    [Fact]
    public async Task OnlyMessagesProcessedLongAgoAreDeleted()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        foreach (var (table, days) in new[] { ("OutboxMessages", 7), ("InternalCommands", 7), ("InboxMessages", 30) })
        {
            await AddMessageAsync(module, table, "old", Now.AddDays(-days).AddMinutes(-1));
            await AddMessageAsync(module, table, "recent", Now.AddDays(-days).AddMinutes(1));
            await AddMessageAsync(module, table, "pending", null);
        }

        var clock = new FakeTimeProvider(Now);
        using var cleaner = await StartCleanerAsync(module, clock);

        // the inbox is the last one of a round
        await WaitForTypesAsync(module, "InboxMessages", ["pending", "recent"]);
        Assert.Equal([["pending"], ["recent"]], await ReadTypesAsync(module, "OutboxMessages"));
        Assert.Equal([["pending"], ["recent"]], await ReadTypesAsync(module, "InternalCommands"));

        // the next round comes by itself
        clock.Advance(TimeSpan.FromHours(1));
        await WaitForTypesAsync(module, "InboxMessages", ["pending"]);
        Assert.Equal([["pending"]], await ReadTypesAsync(module, "OutboxMessages"));
        await cleaner.StopAsync(CancellationToken.None);
    }

    // --retry-parked: a command that ran already must not run again, and a message that waits keeps its attempts
    [Fact]
    public async Task OnlyParkedMessagesGoBackToTheirQueues()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        string[] tables = ["OutboxMessages", "InternalCommands", "InboxMessages"];
        foreach (var table in tables)
        {
            await AddMessageAsync(module, table, "parked", null);
            await AddMessageAsync(module, table, "pending", null);
            await AddMessageAsync(module, table, "processed", Now);
            await module.Database.ExecuteAsync($"UPDATE {table} SET Attempts = 3");
            await module.Database.ExecuteAsync($"UPDATE {table} SET ParkedAt = '2026-01-02' WHERE Type = 'parked'");
        }

        await using var context = module.Database.NewContext();
        var returned = await ParkedMessages.RetryAsync([context], NullLogger.Instance, TestContext.Current.CancellationToken);

        Assert.Equal(3, returned);
        foreach (var table in tables)
        {
            Assert.Equal([["parked", "0"], ["pending", "3"]], await module.Database.ReadAsync(
                $"SELECT Type, Attempts FROM {table} WHERE ProcessedDate IS NULL AND ParkedAt IS NULL ORDER BY Type"));
        }
    }

    private static async Task<ProcessedMessagesCleaner> StartCleanerAsync(SqlModule module, TimeProvider clock)
    {
        using var scope = module.Root.CreateScope();
        var cleaner = new ProcessedMessagesCleaner(module.Root, scope.ServiceProvider.GetRequiredService<ModuleMessagingConfiguration>(), clock,
            NullLogger<ProcessedMessagesCleaner>.Instance);
        await cleaner.StartAsync(TestContext.Current.CancellationToken);
        return cleaner;
    }

    private static Task AddMessageAsync(SqlModule module, string table, string type, DateTimeOffset? processedAt)
    {
        var (content, createdAt) = table == "InternalCommands" ? ("Data", "EnqueuedAt") : ("Content", "OccurredOn");
        // much older than the retention: the time of processing counts
        return module.Database.ExecuteAsync($"""
            INSERT {table} (Id, Type, {content}, {createdAt}, NextAttemptAt, Attempts, ProcessedDate)
            VALUES (NEWID(), @type, '', '2026-01-01', '2026-01-01', 0, {(processedAt is null ? "NULL" : "@processedAt")})
            """, ("@type", type), ("@processedAt", processedAt?.UtcDateTime));
    }

    private static Task<IReadOnlyList<string[]>> ReadTypesAsync(SqlModule module, string table) =>
        module.Database.ReadAsync($"SELECT Type FROM {table} ORDER BY Type");

    private static Task WaitForTypesAsync(SqlModule module, string table, string[] types) =>
        Eventually.WaitUntilAsync(async () => (await ReadTypesAsync(module, table)).Select(r => r[0]).SequenceEqual(types), $"{table} with {string.Join(", ", types)}");
}
