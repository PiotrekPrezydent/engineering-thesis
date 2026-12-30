using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups.Rules;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// one author may wait for three plans of a group at once; without the workers a started run waits for its plan as long as the test
public class AgentPlanLimitTests
{
    private const int Limit = 3;

    [Fact]
    public async Task FourthPlanOfTheAuthorIsRefusedAndItsMessageIsNotKept()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        await host.StopWorkersAsync();
        for (var i = 1; i <= Limit; i++)
            await scenario.StartRunAsync(host, $"prompt {i}");

        await AssertBrokenAsync<AuthorMustNotHaveTooManyPlannedRunsRule>(() => scenario.StartRunAsync(host, "prompt 4"));

        Assert.Equal(["prompt 3", "prompt 2", "prompt 1"], (await scenario.GetMessagesAsync(host, MessageChannel.Agent)).Items.Select(m => m.Content.Text));
        Assert.Equal(Limit, (await scenario.ReadRunsAsync(host)).Count);
        // people are still reachable
        await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "the agent is busy");
    }

    [Fact]
    public async Task PlansOfOthersAndOfOtherGroupsAreNotCounted()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var garage = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.PhoneId, "Garage"));
        await host.ExecuteAsync(new ChooseGroupAgentCommand(garage.GroupId, scenario.PhoneId, scenario.ConfigurationId));
        await host.StopWorkersAsync();
        for (var i = 1; i <= Limit; i++)
            await scenario.StartRunAsync(host, $"prompt {i}");

        await scenario.StartRunAsync(host, "from the laptop", scenario.LaptopId);
        var other = await host.ExecuteAsync<SendGroupMessageCommand, SendGroupMessageResult>(
            new SendGroupMessageCommand(garage.GroupId, scenario.PhoneId, nameof(MessageChannel.Agent), "in the garage"));

        Assert.NotNull(other.AgentRunId);
        Assert.Equal(Limit + 1, (await scenario.ReadRunsAsync(host)).Count);
    }

    // a plan that waits for the author, runs or ended is ready, so it does not hold the next one
    [Fact]
    public async Task OnlyPlansThatAreNotReadyAreCounted()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            Calls((PlanningScenario.GetFolderAlias, "{}")), Text("done"), Text("hello"));
        var scenario = await PlanningScenario.CreateAsync(host);
        await scenario.PlanAsync(host, "folder of photos");
        await scenario.AnswerAsync(host);
        await host.StopWorkersAsync();
        for (var i = 1; i < Limit; i++)
            await scenario.StartRunAsync(host, $"prompt {i}");
        var last = await scenario.StartRunAsync(host, "the third that waits");
        await AssertBrokenAsync<AuthorMustNotHaveTooManyPlannedRunsRule>(() => scenario.StartRunAsync(host, "one too many"));

        await host.ExecuteAsync(new CancelAgentRunCommand(last, scenario.PhoneId));

        await scenario.StartRunAsync(host, "in the place of the cancelled one");
    }
}
