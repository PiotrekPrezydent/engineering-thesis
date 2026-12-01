using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;
using Dara.Server.Modules.Orchestration.Domain.Groups.Rules;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using static Dara.Server.Modules.Orchestration.UnitTests.OrchestrationSamples;

namespace Dara.Server.Modules.Orchestration.UnitTests.AgentRuns;

// PlanGenerating -> AwaitingApproval -> Executing | Rejected, or PlanGenerating -> PlanGenerationFailed
public class AgentRunTests
{
    private readonly RunSamples _samples = new();

    [Fact]
    public void StartFreezesTheSettingsAndTheToolsOfGroupMembers()
    {
        var stranger = Client("Stranger", Ping);
        var phone = _samples.PhoneClient;
        var laptop = _samples.LaptopClient;
        var messageId = Guid.NewGuid();
        _samples.Group.EditEndpoint(phone.Id, new Uri("http://localhost:11434"));

        var run = AgentRun.Start(_samples.Group.ToSnapshot(), [phone.Participant, laptop.Participant, stranger.Participant],
            [.. phone.Tools, .. laptop.Tools, .. stranger.Tools], phone.Id, messageId, "save my battery level");

        Assert.Equal(AgentRunStatus.PlanGenerating, run.Status);
        Assert.Equal(_samples.Group.Id, run.GroupId);
        Assert.Equal("Bob's phone", run.AuthorName);
        Assert.Equal("save my battery level", run.Prompt);
        Assert.Equal("Home", run.Settings.GroupName);
        Assert.Equal(new Uri("http://localhost:11434"), run.Settings.Endpoint);
        Assert.Equal(8, run.Tools.Count);
        Assert.DoesNotContain(run.Tools, t => t.ParticipantId == stranger.Id);
        Assert.Null(run.Plan);
        Assert.Equal(1, run.Version);

        var saveFile = run.Tools.Single(t => t.Name == "FileTools.SaveFile");
        Assert.Equal(phone.Tool("FileTools.SaveFile").ToolId, saveFile.ToolId);
        Assert.Equal("Bob's phone", saveFile.ParticipantName);
        Assert.Equal(SaveFile.Parameters, saveFile.Parameters);

        var started = Assert.IsType<AgentRunStartedDomainEvent>(run.DomainEvents.First());
        Assert.Equal(messageId, started.MessageId);
        Assert.Equal(phone.Id, started.AuthorId);
        Assert.IsType<PlanGenerationRequestedDomainEvent>(run.DomainEvents.Last());
    }

    [Fact]
    public void OnlyAnActiveGroupParticipantStartsARunWithAPrompt()
    {
        var phone = _samples.PhoneClient;
        var laptop = _samples.LaptopClient;
        var stranger = Client("Stranger", Ping);
        var group = _samples.Group.ToSnapshot();
        IReadOnlyList<ParticipantToolSnapshot> tools = [.. phone.Tools, .. laptop.Tools];

        AssertBroken<AuthorMustBeGroupParticipantRule>(() =>
            AgentRun.Start(group, [phone.Participant, stranger.Participant], tools, stranger.Id, Guid.NewGuid(), "ping"));

        // the laptop was revoked, so the query left it out
        AssertBroken<AuthorMustBeActiveParticipantRule>(() =>
            AgentRun.Start(group, [phone.Participant], tools, laptop.Id, Guid.NewGuid(), "ping"));

        AssertBroken<PromptMustBeProvidedRule>(() =>
            AgentRun.Start(group, [phone.Participant, laptop.Participant], tools, phone.Id, Guid.NewGuid(), "  "));
    }

    [Fact]
    public void RunWithoutToolsOfGroupMembersCannotStart()
    {
        var phone = _samples.PhoneClient;
        var stranger = Client("Stranger", Ping);

        AssertBroken<RunMustHaveToolsRule>(() => AgentRun.Start(_samples.Group.ToSnapshot(),
            [phone.Participant, _samples.LaptopClient.Participant, stranger.Participant], stranger.Tools, phone.Id, Guid.NewGuid(),
            "ping"));
    }

    [Fact]
    public void PlanNumbersTheStepsInTheOrderOfTheModel()
    {
        var run = _samples.Start();
        run.ClearDomainEvents();

        run.CreatePlan([
            _samples.Call("FileTools.ReadFile", ("path", "\"/a.txt\"")),
            _samples.Call("Notifications.Notify", ("message", "\"read: {{result:1}}\""))
        ]);

        Assert.Equal(AgentRunStatus.AwaitingApproval, run.Status);
        Assert.Equal([1, 2], run.Plan!.Steps.Select(s => s.Number));
        Assert.All(run.Plan.Steps, s => Assert.Equal(PlanStepStatus.Pending, s.Status));
        Assert.Equal(2, run.Plan.Steps.Select(s => s.Id).Distinct().Count());
        Assert.Equal(_samples.LaptopClient.Tool("Notifications.Notify").ToolId, run.Plan.Steps[1].Call.ToolId);
        Assert.NotNull(run.PlanCreatedAt);
        Assert.IsType<ExecutionPlanCreatedDomainEvent>(Assert.Single(run.DomainEvents));
    }

    [Fact]
    public void PlanWithoutCallsCannotBeCreated()
    {
        var run = _samples.Start();

        AssertBroken<ExecutionPlanMustHaveCallsRule>(() => run.CreatePlan([]));
        Assert.Equal(AgentRunStatus.PlanGenerating, run.Status);
    }

    [Fact]
    public void RunChecksEveryCallAgainAgainstTheCallsBeforeIt()
    {
        var run = _samples.Start();

        var exception = AssertBroken<ToolCallMustFollowRulesRule>(() => run.CreatePlan([
            _samples.Call("Battery.GetLevel"),
            _samples.Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"{{result:2}}\""))
        ]));

        Assert.Equal("content uses result 2, but only results 1-1 exist", exception.BrokenRule.Message);
        Assert.Null(run.Plan);
        Assert.Equal(1, run.Version);
    }

    [Fact]
    public void FailedGenerationKeepsTheReasonAndTakesNoPlan()
    {
        var run = _samples.Start();
        run.ClearDomainEvents();

        run.FailPlanGeneration("the model answered with text only");

        Assert.Equal(AgentRunStatus.PlanGenerationFailed, run.Status);
        Assert.Equal("the model answered with text only", run.FailureReason);
        Assert.False(run.IsGeneratingPlan());
        var failed = Assert.IsType<PlanGenerationFailedDomainEvent>(Assert.Single(run.DomainEvents));
        Assert.Equal("the model answered with text only", failed.Reason);
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.CreatePlan([_samples.Call("Network.Ping")]));
    }

    [Fact]
    public void ApprovedPlanStartsWithItsFirstStep()
    {
        var run = _samples.Start();
        run.CreatePlan([_samples.Call("Network.Ping"), _samples.Call("Battery.GetLevel")]);
        run.ClearDomainEvents();

        run.ApprovePlan(_samples.PhoneClient.Id);

        Assert.Equal(AgentRunStatus.Executing, run.Status);
        Assert.NotNull(run.DecidedAt);
        Assert.IsType<ExecutionPlanApprovedDomainEvent>(run.DomainEvents.First());
        var ready = Assert.IsType<PlanStepReadyDomainEvent>(run.DomainEvents.Last());
        Assert.Equal(RunSamples.Step(run, 1).Id, ready.StepId);
        Assert.True(run.CanSendStep(ready.StepId));
        Assert.False(run.CanSendStep(RunSamples.Step(run, 2).Id));
    }

    [Fact]
    public void AuthorRejectsTheWholePlan()
    {
        var run = _samples.Start();
        run.CreatePlan([_samples.Call("Network.Ping")]);
        run.ClearDomainEvents();

        run.RejectPlan(_samples.PhoneClient.Id);

        Assert.Equal(AgentRunStatus.Rejected, run.Status);
        Assert.NotNull(run.EndedAt);
        Assert.IsType<AgentRunRejectedDomainEvent>(Assert.Single(run.DomainEvents));
        Assert.False(run.CanSendStep(RunSamples.Step(run, 1).Id));
    }

    [Fact]
    public void OnlyTheAuthorDecidesAndOnlyOnceAboutAReadyPlan()
    {
        var run = _samples.Start();
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.ApprovePlan(_samples.PhoneClient.Id));

        run.CreatePlan([_samples.Call("Network.Ping")]);
        AssertBroken<OnlyAuthorCanDecideAboutPlanRule>(() => run.ApprovePlan(_samples.LaptopClient.Id));
        AssertBroken<OnlyAuthorCanDecideAboutPlanRule>(() => run.RejectPlan(_samples.LaptopClient.Id));

        run.ApprovePlan(_samples.PhoneClient.Id);
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.ApprovePlan(_samples.PhoneClient.Id));
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.RejectPlan(_samples.PhoneClient.Id));
    }

    [Fact]
    public void EveryChangeOfPlanningRaisesTheVersion()
    {
        var run = _samples.Start();
        Assert.Equal(1, run.Version);

        run.CreatePlan([_samples.Call("Network.Ping")]);
        Assert.Equal(2, run.Version);

        run.ApprovePlan(_samples.PhoneClient.Id);
        Assert.Equal(3, run.Version);
    }
}
