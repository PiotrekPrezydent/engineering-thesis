using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Integration.AgentRuns;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

public class PlanDecisionTests
{
    [Fact]
    public async Task AuthorApprovesTheWholePlan()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await CreatedPlanAsync(host, scenario);

        await host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId));

        var approved = await host.WaitForPublishedAsync<AgentRunStatusChangedIntegrationEvent>(e => e.AgentRunId == runId, "approved plan");
        Assert.Equal((scenario.PhoneId, scenario.GroupId, "Executing"), (approved.AuthorId, approved.GroupId, approved.Status));
        Assert.Equal("Executing", (await GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task AuthorRejectsTheWholePlan()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await CreatedPlanAsync(host, scenario);

        await host.ExecuteAsync(new RejectExecutionPlanCommand(runId, scenario.PhoneId));

        var rejected = await host.WaitForPublishedAsync<AgentRunStatusChangedIntegrationEvent>(e => e.AgentRunId == runId, "rejected plan");
        Assert.Equal("Rejected", rejected.Status);
        Assert.Equal("Rejected", (await GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task AuthorCancelsBeforeTheDecision()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await CreatedPlanAsync(host, scenario);

        await host.ExecuteAsync(new CancelAgentRunCommand(runId, scenario.PhoneId));

        var ended = await host.WaitForPublishedAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "cancelled run");
        Assert.Equal("Cancelled", ended.Status);
        Assert.Equal("Cancelled", (await GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task OnlyTheAuthorDecidesAndOnlyOnce()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls(("BobLaptop_Camera_TakePhoto", "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await CreatedPlanAsync(host, scenario);

        await AssertBrokenAsync<OnlyAuthorCanDecideAboutPlanRule>(() => host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.LaptopId)));
        await AssertBrokenAsync<OnlyAuthorCanDecideAboutPlanRule>(() => host.ExecuteAsync(new RejectExecutionPlanCommand(runId, scenario.StrangerId)));
        Assert.Equal("AwaitingApproval", (await GetRunAsync(host, runId)).Status);

        await host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId));

        await AssertBrokenAsync<AgentRunMustBeInStatusRule>(() => host.ExecuteAsync(new RejectExecutionPlanCommand(runId, scenario.PhoneId)));
        Assert.Equal("Executing", (await GetRunAsync(host, runId)).Status);
    }

    [Fact]
    public async Task FailedGenerationHasNoPlanToApprove()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Throws(new InvalidOperationException("down")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await GenerateExecutionPlanTests.StartAsync(host, scenario, "take a photo");
        await host.WaitForPublishedAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "failed plan");

        await AssertBrokenAsync<AgentRunMustBeInStatusRule>(() => host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId)));
    }

    private static async Task<Guid> CreatedPlanAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        var runId = await GenerateExecutionPlanTests.StartAsync(host, scenario, "take a photo on my laptop");
        await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "created plan");
        return runId;
    }

    private static async Task<AgentRunDto> GetRunAsync(GroupsModuleHost host, Guid runId)
    {
        return (await host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId)))!;
    }

    private static async Task AssertBrokenAsync<TRule>(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
    }
}
