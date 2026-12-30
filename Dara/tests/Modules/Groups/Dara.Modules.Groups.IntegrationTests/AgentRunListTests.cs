using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Domain.GroupMessages;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// the host asks for the runs the client may see, so a list never has a run whose id it was not given
public class AgentRunListTests
{
    [Fact]
    public async Task ListShowsWhatWasAskedAndHowItEnded()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            [.. PlanningScenario.PhotoPlan, Text("hello"), Throws(new InvalidOperationException("down"))]);
        var scenario = await PlanningScenario.CreateAsync(host);
        var planned = await scenario.PlanAsync(host, "save a photo");
        var answered = await scenario.AnswerAsync(host, "say hello", scenario.LaptopId);
        var failed = await scenario.StartRunAsync(host, "break");
        await host.WaitForEmptyQueuesAsync();

        var page = await GetAsync(host, [planned, answered, failed]);

        Assert.Null(page.NextCursor);
        Assert.Equal(
        [
            (failed, scenario.PhoneId, "break", "PlanGenerationFailed", "the model provider failed", true, 0),
            (answered, scenario.LaptopId, "say hello", "Completed", null, true, 0),
            (planned, scenario.PhoneId, "save a photo", "AwaitingApproval", null, false, 3)
        ], page.Items.Select(r => (r.AgentRunId, r.AuthorId, r.Prompt, r.Status, r.FailureReason, r.EndedAt is not null, r.StepCount)));
        Assert.All(page.Items, r => Assert.Equal(scenario.GroupId, r.GroupId));
    }

    [Fact]
    public async Task ListHasOnlyTheGivenRunsOfTheChosenGroup()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var garage = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.PhoneId, "Garage"));
        await host.ExecuteAsync(new ChooseGroupAgentCommand(garage.GroupId, scenario.PhoneId, scenario.ConfigurationId));
        var home = await scenario.StartRunAsync(host, "at home");
        var hidden = await scenario.StartRunAsync(host, "not for this client");
        var other = (await host.ExecuteAsync<SendGroupMessageCommand, SendGroupMessageResult>(
            new SendGroupMessageCommand(garage.GroupId, scenario.PhoneId, nameof(MessageChannel.Agent), "in the garage"))).AgentRunId!.Value;

        Assert.Equal([other, home], (await GetAsync(host, [home, other])).Items.Select(r => r.AgentRunId));
        Assert.Equal([home], (await GetAsync(host, [home, other], scenario.GroupId)).Items.Select(r => r.AgentRunId));
        Assert.Empty((await GetAsync(host, [])).Items);
        Assert.Equal([hidden], (await GetAsync(host, [hidden])).Items.Select(r => r.AgentRunId));
    }

    [Fact]
    public async Task PagesGiveEveryRunOnceNewestFirst()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("1"), Text("2"), Text("3"), Text("4"));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runs = new List<Guid>();
        for (var i = 0; i < 4; i++)
            runs.Add(await scenario.AnswerAsync(host));

        var first = await GetAsync(host, runs, limit: 2);
        var second = await GetAsync(host, runs, limit: 2, cursor: first.NextCursor);

        // the last page is full and still has no next one
        Assert.Equal((2, 2, null), (first.Items.Count, second.Items.Count, second.NextCursor));
        Assert.Equal(Enumerable.Reverse(runs), first.Items.Concat(second.Items).Select(r => r.AgentRunId));
        Assert.Equal(runs[^1], (await GetAsync(host, runs, cursor: "nonsense")).Items[0].AgentRunId);
    }

    private static Task<AgentRunsPage> GetAsync(GroupsModuleHost host, List<Guid> ids, Guid? groupId = null, string? cursor = null, int limit = 50) =>
        host.QueryAsync<GetAgentRunsQuery, AgentRunsPage>(new GetAgentRunsQuery(ids, groupId, cursor, limit));
}
