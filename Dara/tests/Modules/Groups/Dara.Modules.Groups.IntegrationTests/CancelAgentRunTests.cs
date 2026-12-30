using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// the laptop asked for the run in the group of the phone; only these two may stop it, and only before its end
public class CancelAgentRunTests
{
    private const string StoppedByOwner = "the owner of the group stopped the run";

    [Theory]
    [InlineData("PlanGenerating")]
    [InlineData("AwaitingApproval")]
    [InlineData("Executing")]
    public async Task AuthorStopsItsRunWithoutAReason(string status)
    {
        await using var run = await StartedRun.CreateAsync(status);

        await run.CancelAsync(run.Scenario.LaptopId);

        await run.AssertCancelledAsync(null);
    }

    [Theory]
    [InlineData("PlanGenerating")]
    [InlineData("AwaitingApproval")]
    [InlineData("Executing")]
    public async Task OwnerOfTheGroupStopsTheRunAndTheReasonNamesIt(string status)
    {
        await using var run = await StartedRun.CreateAsync(status);

        await run.CancelAsync(run.Scenario.PhoneId);

        await run.AssertCancelledAsync(StoppedByOwner);
    }

    [Theory]
    [InlineData("PlanGenerating")]
    [InlineData("AwaitingApproval")]
    [InlineData("Executing")]
    public async Task OtherMembersCannotStopTheRun(string status)
    {
        await using var run = await StartedRun.CreateAsync(status);
        await run.Scenario.JoinAsync(run.Host, run.Scenario.StrangerId);
        await AssertBrokenAsync<OnlyAuthorOrGroupOwnerCanCancelRunRule>(() => run.CancelAsync(run.Scenario.StrangerId));

        await run.Host.ExecuteAsync(new LeaveGroupCommand(run.Scenario.GroupId, run.Scenario.StrangerId));
        await AssertBrokenAsync<OnlyAuthorOrGroupOwnerCanCancelRunRule>(() => run.CancelAsync(run.Scenario.StrangerId));

        Assert.Equal((status, null), ((await run.GetAsync()).Status, (await run.GetAsync()).EndedAt));
    }

    // the server stops the run of an author who left a moment later, until then the author may do it
    [Theory]
    [InlineData("AwaitingApproval")]
    [InlineData("Executing")]
    public async Task AuthorWhoLeftTheGroupStillStopsItsRun(string status)
    {
        await using var run = await StartedRun.CreateAsync(status);
        await run.Host.StopWorkersAsync();
        await run.Host.ExecuteAsync(new LeaveGroupCommand(run.Scenario.GroupId, run.Scenario.LaptopId));

        await run.CancelAsync(run.Scenario.LaptopId);

        var stopped = await run.GetAsync();
        Assert.Equal(("Cancelled", null), (stopped.Status, stopped.FailureReason));
    }

    [Theory]
    [InlineData("Completed")]
    [InlineData("PlanGenerationFailed")]
    [InlineData("Rejected")]
    [InlineData("Failed")]
    [InlineData("Cancelled")]
    public async Task EndedRunCannotBeStopped(string status)
    {
        await using var run = await StartedRun.CreateAsync(status);
        var before = await run.GetAsync();
        Assert.Equal(status, before.Status);

        await AssertBrokenAsync<AgentRunMustBeInStatusRule>(() => run.CancelAsync(run.Scenario.LaptopId));
        await AssertBrokenAsync<AgentRunMustBeInStatusRule>(() => run.CancelAsync(run.Scenario.PhoneId));

        var after = await run.GetAsync();
        Assert.Equal((status, before.FailureReason, before.EndedAt), (after.Status, after.FailureReason, after.EndedAt));
    }

    [Fact]
    public async Task OwnerWhoAskedItselfStopsTheRunWithoutAReason()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host);

        await host.ExecuteAsync(new CancelAgentRunCommand(runId, scenario.PhoneId));

        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal(("Cancelled", null), (run.Status, run.FailureReason));
    }

    // the run of a deleted group is stopped by the server a moment later, until then both may do it themselves
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunOfADeletedGroupCanStillBeStopped(bool byOwner)
    {
        await using var run = await StartedRun.CreateAsync("AwaitingApproval");
        await run.Host.StopWorkersAsync();
        await run.Host.ExecuteAsync(new DeleteGroupCommand(run.Scenario.GroupId, run.Scenario.PhoneId));

        await run.CancelAsync(byOwner ? run.Scenario.PhoneId : run.Scenario.LaptopId);

        var stopped = await run.GetAsync();
        Assert.Equal(("Cancelled", byOwner ? StoppedByOwner : null), (stopped.Status, stopped.FailureReason));
    }

    // the deletion stops the runs it finds, this one is saved after it
    [Fact]
    public async Task RunSavedJustAfterItsGroupWasDeletedStopsWithoutAskingTheModel()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);

        var sent = await host.Root.SaveAfterAsync<SendGroupMessageCommandHandler, SendGroupMessageResult>(
            handler => handler.HandleAsync(new SendGroupMessageCommand(scenario.GroupId, scenario.PhoneId, nameof(MessageChannel.Agent), "save a photo")),
            async () =>
            {
                await host.ExecuteAsync(new DeleteGroupCommand(scenario.GroupId, scenario.PhoneId));
                await host.WaitForEmptyQueuesAsync();
            });
        await host.WaitForEmptyQueuesAsync();

        var run = await PlanningScenario.GetRunAsync(host, sent.AgentRunId!.Value);
        Assert.Equal(("Cancelled", "the group was deleted"), (run.Status, run.FailureReason));
        Assert.Empty(host.Model.Client.Requests);
    }

    // a run of the laptop brought to the status; a model that would still work on the plan waits for the end of the test
    private sealed class StartedRun : IAsyncDisposable
    {
        private readonly TaskCompletionSource _model = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public GroupsModuleHost Host { get; private set; } = null!;
        public PlanningScenario Scenario { get; private set; } = null!;
        public Guid Id { get; private set; }

        public static async Task<StartedRun> CreateAsync(string status)
        {
            var run = new StartedRun();
            run.Host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(ModelTimeoutSeconds: 60), status switch
            {
                "PlanGenerating" => [WaitsFor(run._model.Task, Text("too late"))],
                "Completed" => [Text("hello")],
                "PlanGenerationFailed" => [Throws(new InvalidOperationException("down"))],
                _ => PlanningScenario.PhotoPlan
            });
            run.Scenario = await PlanningScenario.CreateAsync(run.Host);
            run.Id = await run.Scenario.StartRunAsync(run.Host, authorId: run.Scenario.LaptopId);

            if (status is "Completed" or "PlanGenerationFailed")
            {
                await run.Host.WaitForEmptyQueuesAsync();
                return run;
            }

            if (status == "PlanGenerating")
                return run;

            await run.Host.Published.WaitForAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == run.Id, "the plan");
            if (status == "Rejected")
                await run.Host.ExecuteAsync(new RejectExecutionPlanCommand(run.Id, run.Scenario.LaptopId));
            if (status == "Cancelled")
                await run.CancelAsync(run.Scenario.LaptopId);
            if (status is "Executing" or "Failed")
            {
                await run.Host.ExecuteAsync(new ApproveExecutionPlanCommand(run.Id, run.Scenario.LaptopId));
                // the first step is with its device, so the cancel does not race with the request of the step
                await run.Host.WaitForEmptyQueuesAsync();
            }

            if (status == "Failed")
            {
                var call = Assert.Single(run.Host.Published.Of<ToolCallAssignedIntegrationEvent>());
                await run.Host.ExecuteAsync(new RejectToolCallCommand(call.ToolCallId, call.MemberId, "no camera"));
                await run.Host.WaitForEmptyQueuesAsync();
            }

            return run;
        }

        public Task CancelAsync(Guid requesterId) => Host.ExecuteAsync(new CancelAgentRunCommand(Id, requesterId));

        public Task<Application.AgentRuns.Queries.Dtos.AgentRunDto> GetAsync() => PlanningScenario.GetRunAsync(Host, Id);

        // the run, the event for its clients and the message of the server in the channel say the same
        public async Task AssertCancelledAsync(string? reason)
        {
            var run = await GetAsync();
            Assert.Equal(("Cancelled", reason), (run.Status, run.FailureReason));
            Assert.NotNull(run.EndedAt);
            Assert.All(run.Steps.Where(s => s.Status != "Requested"), s => Assert.Equal("Cancelled", s.Status));

            _model.TrySetResult();
            await Host.WaitForEmptyQueuesAsync();
            var ended = Assert.Single(Host.Published.Of<AgentRunEndedIntegrationEvent>());
            Assert.Equal((Id, "Cancelled", reason), (ended.AgentRunId, ended.Status, ended.FailureReason));
            var message = (await Scenario.GetMessagesAsync(Host, MessageChannel.Agent)).Items.Single(m => m.Content.Kind == "RunEnded");
            Assert.Equal((new MessageAuthorDto("Server", null, "Server"), Id), (message.Author, message.Content.AgentRunId));

            // nothing that came after the end changed it
            run = await GetAsync();
            Assert.Equal(("Cancelled", reason), (run.Status, run.FailureReason));
            Assert.All(run.Steps, s => Assert.Equal("Cancelled", s.Status));
        }

        public async ValueTask DisposeAsync()
        {
            _model.TrySetResult();
            await Host.DisposeAsync();
        }
    }
}
