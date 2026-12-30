using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentUsage;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Application.Groups.Queries.GetMemberGroups;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetAssignedToolCalls;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetOverdueToolCalls;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.Extensions.DependencyInjection;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests.Groups;

// the lists of the module as sql: another provider sorts ids and compares texts in its own way
public class GroupsQueriesTests(LocalDbInstance server)
{
    private static readonly DateTime Noon = Now;

    // the ids of sql server have another order than those of .net, so a page may lose or repeat the messages of one moment
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task PagesOfMessagesOfOneMomentHaveEveryMessageOnce(int limit)
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var messages = Enumerable.Range(1, 7).Select(i => home.Group.SendMessage(home.Phone, MessageChannel.Chat, $"message {i}", Now)).ToArray();
        await module.AddAsync([.. messages]);
        await module.Database.ExecuteAsync("UPDATE GroupMessages SET SentAt = @time", ("@time", Noon));

        var pages = await ReadPagesAsync<GroupMessageDto>(async cursor =>
        {
            var page = await module.QueryAsync<GetGroupMessagesQuery, GroupMessagesPage>(new GetGroupMessagesQuery(home.Group.Id.Value, nameof(MessageChannel.Chat), cursor, limit));
            return (page.Items, page.NextCursor);
        });

        AssertPages(pages, limit, 7);
        Assert.Equal(messages.Select(m => m.Id.Value).Order(), pages.SelectMany(p => p).Select(m => m.MessageId).Order());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task PagesOfRunsOfOneMomentHaveEveryRunOnce(int limit)
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var runs = new List<Guid>();
        for (var i = 0; i < 6; i++)
            runs.Add((await home.SaveRunAsync(module)).Id.Value);
        await module.Database.ExecuteAsync("UPDATE AgentRuns SET StartedAt = @time", ("@time", Noon));

        var pages = await ReadPagesAsync<AgentRunSummaryDto>(async cursor =>
        {
            var page = await module.QueryAsync<GetAgentRunsQuery, AgentRunsPage>(new GetAgentRunsQuery(runs, null, cursor, limit));
            return (page.Items, page.NextCursor);
        });

        AssertPages(pages, limit, 6);
        Assert.Equal(runs.Order(), pages.SelectMany(p => p).Select(r => r.AgentRunId).Order());
    }

    // the precision of the column is the one of .net, a rounded time would skip messages at the border of a page
    [Fact]
    public async Task NewestMessagesAreTheFirstOnesAlsoWhenTheyDifferByOneTick()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var messages = Enumerable.Range(1, 5).Select(i => home.Group.SendMessage(home.Phone, MessageChannel.Chat, $"{i}", Now)).ToArray();
        await module.AddAsync([.. messages]);
        for (var i = 0; i < messages.Length; i++)
            await SetTimeAsync(module, messages[i], Noon.AddTicks(i));

        var pages = await ReadPagesAsync<GroupMessageDto>(async cursor =>
        {
            var page = await module.QueryAsync<GetGroupMessagesQuery, GroupMessagesPage>(new GetGroupMessagesQuery(home.Group.Id.Value, null, cursor, 2));
            return (page.Items, page.NextCursor);
        });

        Assert.Equal(messages.Reverse().Select(m => m.Id.Value), pages.SelectMany(p => p).Select(m => m.MessageId));
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("1_2")]
    [InlineData("9999999999999999999_6f9619ff8b86d011b42d00cf4fc964ff")]
    public async Task BadCursorStartsFromTheNewestMessage(string cursor)
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var (older, newer) = (home.Group.SendMessage(home.Phone, MessageChannel.Chat, "older", Now), home.Group.SendMessage(home.Phone, MessageChannel.Chat, "newer", Now));
        await module.AddAsync(older, newer);
        await SetTimeAsync(module, older, Noon);
        await SetTimeAsync(module, newer, Noon.AddMinutes(1));

        var page = await module.QueryAsync<GetGroupMessagesQuery, GroupMessagesPage>(new GetGroupMessagesQuery(home.Group.Id.Value, null, cursor, 1));

        Assert.Equal(newer.Id.Value, Assert.Single(page.Items).MessageId);
    }

    [Fact]
    public async Task HistoryShowsOnlyTheGroupAndTheChannelAskedForWithTheRunOfAPrompt()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var other = await Home.SaveAsync(module, "Other");
        var (prompt, run) = home.NewRun("check the battery");
        await module.AddAsync(prompt, run, home.Group.SendMessage(home.Phone, MessageChannel.Chat, "hello", Now), other.Group.SendMessage(other.Phone, MessageChannel.Agent, "elsewhere", Now));

        var page = await module.QueryAsync<GetGroupMessagesQuery, GroupMessagesPage>(new GetGroupMessagesQuery(home.Group.Id.Value, nameof(MessageChannel.Agent), null));

        var message = Assert.Single(page.Items);
        Assert.Equal((prompt.Id.Value, (Guid?)run.Id.Value), (message.MessageId, message.AgentRunId));
        Assert.Equal("Phone", message.Author.Name);
    }

    [Fact]
    public async Task RunsAreListedWithTheirPromptAndNumberOfSteps()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var other = await Home.SaveAsync(module, "Other");
        var planned = await home.SaveApprovedRunAsync(module, steps: 3);
        var waiting = await home.SaveRunAsync(module, "turn on the light");
        var elsewhere = await other.SaveRunAsync(module);
        var hidden = await home.SaveRunAsync(module);
        await module.Database.ExecuteAsync("UPDATE AgentRuns SET StartedAt = @time WHERE Id = @id", ("@time", Noon.AddMinutes(-1)), ("@id", planned.Id.Value));

        // the caller may see three runs, one of them in another group
        var page = await module.QueryAsync<GetAgentRunsQuery, AgentRunsPage>(
            new GetAgentRunsQuery([planned.Id.Value, waiting.Id.Value, elsewhere.Id.Value], home.Group.Id.Value, null));

        Assert.Equal([(waiting.Id.Value, "turn on the light", 0), (planned.Id.Value, "check the battery", 3)],
            page.Items.Select(r => (r.AgentRunId, r.Prompt, r.StepCount)));
        Assert.DoesNotContain(page.Items, r => r.AgentRunId == hidden.Id.Value);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task MemberSeesItsGroupsByNameWithoutTheDeletedOnes()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module, "Work");
        await Home.SaveAsync(module, "Not mine");
        var (deleted, garden) = (Group.Create(home.Phone.Id, "Deleted", Now), Group.Create(home.Phone.Id, "Garden", Now));
        var tablet = Home.NewMember("Tablet");
        garden.Join(tablet, garden.JoinCode.Value, Now);
        deleted.Delete(home.Phone.Id, Now);
        await module.AddAsync(tablet, deleted, garden);

        var groups = await module.QueryAsync<GetMemberGroupsQuery, List<MemberGroupDto>>(new GetMemberGroupsQuery(home.Phone.Id.Value));

        Assert.Equal([("Garden", "Phone", 2), ("Work", "Phone", 1)], groups.Select(g => (g.Name, g.OwnerName, g.MemberCount)));
    }

    // the usage of an account comes from all its runs, also those in the groups of others
    [Fact]
    public async Task UsageOfAnAccountAddsUpItsRuns()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var other = await Home.SaveAsync(module);
        foreach (var (owner, input, output) in new[] { (home, 100, 10), (home, 20, 3), (other, 7, 7) })
        {
            var (message, run) = owner.NewRun("check the battery");
            run.RecordUsage(new TokenUsage(input, output));
            await module.AddAsync(message, run);
        }

        var usage = Assert.Single(await module.QueryAsync<GetAgentUsageQuery, List<AgentUsageDto>>(new GetAgentUsageQuery(home.Owner.Id.Value)));

        Assert.Equal((2, 120L, 13L), (usage.RunCount, usage.InputTokens, usage.OutputTokens));
    }

    [Fact]
    public async Task WaitingCallsAreListedOldestFirstForTheirDeviceAndForTheTimeOut()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var calls = new List<MemberToolCall>();
        for (var i = 0; i < 4; i++)
        {
            var run = await home.SaveApprovedRunAsync(module, steps: 1);
            await module.SaveAsync(async services =>
            {
                var saved = await services.GetRequiredService<IAgentRunRepository>().GetByIdAsync(run.Id);
                var call = saved.RequestStep(saved.Plan!.NextStep!.ToolCallId, new Dictionary<MemberToolCallId, string>(), Now)!;
                if (i == 3)
                    call.Complete(home.Phone.Id, [home.Phone.Id], true, "87", null, Now);
                calls.Add(call);
                await services.GetRequiredService<IMemberToolCallRepository>().AddAsync(call);
            });
        }
        // the third one is the oldest, the fourth one has ended
        foreach (var (index, minute) in new[] { (0, 2), (1, 3), (2, 1), (3, 0) })
            await module.Database.ExecuteAsync("UPDATE MemberToolCalls SET CreatedAt = @time WHERE Id = @id",
                ("@time", Noon.AddMinutes(minute)), ("@id", calls[index].Id.Value));

        var assigned = await module.QueryAsync<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>(new GetAssignedToolCallsQuery(home.Phone.Id.Value));
        var overdue = await module.QueryAsync<GetOverdueToolCallsQuery, List<OverdueToolCallDto>>(new GetOverdueToolCallsQuery(Noon.AddMinutes(2.5)));

        Assert.Equal(new[] { 2, 0, 1 }.Select(i => calls[i].Id.Value), assigned.Select(c => c.ToolCallId));
        Assert.Equal(new[] { 2, 0 }.Select(i => calls[i].Id.Value), overdue.Select(c => c.ToolCallId));

        await module.Database.ExecuteAsync("UPDATE Groups SET MemberIds = '[]' WHERE Id = @id", ("@id", home.Group.Id.Value));
        Assert.Empty(await module.QueryAsync<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>(new GetAssignedToolCallsQuery(home.Phone.Id.Value)));
    }

    private static Task SetTimeAsync(SqlModule module, GroupMessage message, DateTime time) =>
        module.Database.ExecuteAsync("UPDATE GroupMessages SET SentAt = @time WHERE Id = @id", ("@time", time), ("@id", message.Id.Value));

    // follows the cursors to the last page
    private static async Task<List<IReadOnlyList<T>>> ReadPagesAsync<T>(Func<string?, Task<(IReadOnlyList<T> Items, string? NextCursor)>> read)
    {
        var pages = new List<IReadOnlyList<T>>();
        string? cursor = null;
        do
        {
            (var items, cursor) = await read(cursor);
            pages.Add(items);
        } while (cursor is not null && pages.Count < 20);

        return pages;
    }

    private static void AssertPages<T>(List<IReadOnlyList<T>> pages, int limit, int count)
    {
        Assert.Equal((count + limit - 1) / limit, pages.Count);
        Assert.All(pages.SkipLast(1), page => Assert.Equal(limit, page.Count));
        Assert.Equal(count, pages.Sum(p => p.Count));
    }
}
