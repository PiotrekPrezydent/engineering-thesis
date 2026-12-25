using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Integration.AgentRuns;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

public class PlanDecisionTests
{
    [Fact]
    public async Task AuthorApprovesTheWholePlan()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host, "take a photo on my laptop");

        await host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId));

        var approved = await host.Published.WaitForAsync<AgentRunStatusChangedIntegrationEvent>(e => e.AgentRunId == runId, "approved plan");
        Assert.Equal((scenario.PhoneId, scenario.GroupId, "Executing"), (approved.AuthorId, approved.GroupId, approved.Status));
        Assert.Equal("Executing", (await PlanningScenario.GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task AuthorRejectsTheWholePlan()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host, "take a photo on my laptop");

        await host.ExecuteAsync(new RejectExecutionPlanCommand(runId, scenario.PhoneId));

        var rejected = await host.Published.WaitForAsync<AgentRunStatusChangedIntegrationEvent>(e => e.AgentRunId == runId, "rejected plan");
        Assert.Equal("Rejected", rejected.Status);
        Assert.Equal("Rejected", (await PlanningScenario.GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task AuthorCancelsBeforeTheDecision()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host, "take a photo on my laptop");

        await host.ExecuteAsync(new CancelAgentRunCommand(runId, scenario.PhoneId));

        var ended = await host.Published.WaitForAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "cancelled run");
        Assert.Equal("Cancelled", ended.Status);
        Assert.Equal("Cancelled", (await PlanningScenario.GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task OnlyTheAuthorDecidesAndOnlyOnce()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host, "take a photo on my laptop");

        await AssertBrokenAsync<OnlyAuthorCanDecideAboutPlanRule>(() => host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.LaptopId)));
        await AssertBrokenAsync<OnlyAuthorCanDecideAboutPlanRule>(() => host.ExecuteAsync(new RejectExecutionPlanCommand(runId, scenario.StrangerId)));
        Assert.Equal("AwaitingApproval", (await PlanningScenario.GetRunAsync(host, runId)).Status);

        await host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId));

        await AssertBrokenAsync<AgentRunMustBeInStatusRule>(() => host.ExecuteAsync(new RejectExecutionPlanCommand(runId, scenario.PhoneId)));
        Assert.Equal("Executing", (await PlanningScenario.GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task FailedGenerationHasNoPlanToApprove()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Throws(new InvalidOperationException("down")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host, "take a photo");
        await host.Published.WaitForAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "failed plan");

        await AssertBrokenAsync<AgentRunMustBeInStatusRule>(() => host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId)));
    }
}
