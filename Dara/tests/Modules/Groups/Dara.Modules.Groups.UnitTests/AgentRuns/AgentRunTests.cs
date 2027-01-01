using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.Events;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups.Rules;
using static Dara.Modules.Groups.UnitTests.AgentRuns.RunSamples;
using static Dara.Modules.Groups.UnitTests.GroupsSamples;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Groups.UnitTests.AgentRuns;

// PlanGenerating -> AwaitingApproval -> Executing | Rejected, or PlanGenerating -> PlanGenerationFailed | Completed with a text
public class AgentRunTests
{
    private readonly RunSamples _samples = new();

    [Fact]
    public void StartFreezesTheConfigurationAndTheToolsOfGroupMembers()
    {
        var stranger = Client("Stranger", Ping);
        var phone = _samples.PhoneClient;
        var laptop = _samples.LaptopClient;
        var message = _samples.Prompt("save my battery level");

        var run = _samples.Group.StartAgentRun(message, phone.Member, _samples.AgentOwner.TakeSnapshot(_samples.Configuration.Id),
            [phone.Snapshot, laptop.Snapshot, laptop.Snapshot, stranger.Snapshot], 0, Now);

        Assert.Equal(AgentRunStatus.PlanGenerating, run.Status);
        Assert.Equal(_samples.Group.Id, run.GroupId);
        Assert.Equal(message.Id, run.MessageId);
        Assert.Equal("Bob's phone", run.AuthorName);
        Assert.Equal("Home", run.Group.Name);
        Assert.Equal((phone.Member.UserId, _samples.Configuration.Id), (run.Configuration.AgentOwnerId, run.Configuration.ConfigurationId));
        Assert.Equal(("google", "gemini-2.5-flash", "be short"),
            (run.Configuration.ProviderName, run.Configuration.ModelName, run.Configuration.SystemPrompt));
        Assert.Equal([phone.Id, laptop.Id], run.ParticipantIds);
        Assert.Equal(8, run.Group.GetTools().Count);
        Assert.Null(run.Plan);
        Assert.Equal(TokenUsage.None, run.TokenUsage);

        var saveFile = phone.Tool("FileTools.SaveFile");
        Assert.Equal(phone.Id, run.Group.GetExecutor(saveFile.ToolId).MemberId);
        Assert.Equal("Saves a file", run.Group.GetTools().Single(t => t.ToolId == saveFile.ToolId).Description);

        var started = Assert.IsType<AgentRunStartedDomainEvent>(run.DomainEvents.First());
        Assert.Equal(message.Id, started.MessageId);
        Assert.Equal(phone.Id, started.AuthorId);
        Assert.Equal([phone.Id, laptop.Id], started.ParticipantIds);
        Assert.Equal(phone.Member.UserId, Assert.IsType<PlanGenerationRequestedDomainEvent>(run.DomainEvents.Last()).AgentOwnerId);
    }

    [Fact]
    public void OnlyAnActiveGroupMemberStartsARunWithAPrompt()
    {
        var group = _samples.Group;
        var stranger = Client("Stranger", Ping);
        var laptop = _samples.LaptopClient;

        AssertBroken<OnlyActualGroupMemberCanSendMessageRule>(() => group.SendMessage(stranger.Member, MessageChannel.Agent, "ping", Now));
        AssertBroken<MessageTextMustBeProvidedRule>(() => group.SendMessage(laptop.Member, MessageChannel.Agent, "  ", Now));
        AssertBroken<MessageTextMustBeProvidedRule>(() => group.SendMessage(laptop.Member, MessageChannel.Chat, "  ", Now));

        var message = group.SendMessage(laptop.Member, MessageChannel.Agent, "ping", Now);
        laptop.Member.MarkRevoked(_samples.Group.OwnerId);

        AssertBroken<AuthorMustNotBeRevokedRule>(() => group.SendMessage(laptop.Member, MessageChannel.Agent, "ping", Now));
        AssertBroken<AuthorMustNotBeRevokedRule>(() =>
            group.StartAgentRun(message, laptop.Member, _samples.AgentOwner.TakeSnapshot(_samples.Configuration.Id), [], 0, Now));
    }

    [Fact]
    public void AuthorHasAtMostThreePromptsBeingPlanned()
    {
        var message = _samples.Prompt("ping");
        AgentRun Start(int plannedRuns) => _samples.Group.StartAgentRun(message, _samples.PhoneClient.Member,
            _samples.AgentOwner.TakeSnapshot(_samples.Configuration.Id), [_samples.PhoneClient.Snapshot], plannedRuns, Now);

        AssertBroken<AuthorMustNotHaveTooManyPlannedRunsRule>(() => Start(3));
        Assert.Equal(AgentRunStatus.PlanGenerating, Start(2).Status);
    }

    // the prompt was sent while the author was still a member
    [Fact]
    public void AuthorWhoLeftTheGroupStartsNoRun()
    {
        var group = _samples.Group;
        var laptop = _samples.LaptopClient;
        var message = group.SendMessage(laptop.Member, MessageChannel.Agent, "ping", Now);
        group.Leave(laptop.Id, Now);

        AssertBroken<OnlyActualGroupMemberCanSendMessageRule>(() =>
            group.StartAgentRun(message, laptop.Member, _samples.AgentOwner.TakeSnapshot(_samples.Configuration.Id), [], 0, Now));
    }

    [Fact]
    public void RunTakesOnlyAPromptOfItsAuthorFromThisGroup()
    {
        var phone = _samples.PhoneClient.Member;
        var chat = _samples.Group.SendMessage(phone, MessageChannel.Chat, "ping", Now);
        var promptOfAnother = _samples.Group.SendMessage(_samples.LaptopClient.Member, MessageChannel.Agent, "ping", Now);
        var other = GroupOf(_samples.PhoneClient);
        other.ChooseAgent(phone.Id, _samples.AgentOwner, _samples.Configuration.Id);
        var promptOfAnotherGroup = other.SendMessage(phone, MessageChannel.Agent, "ping", Now);

        Assert.All(new[] { chat, promptOfAnother, promptOfAnotherGroup }, message => Assert.Throws<ArgumentException>(() =>
            _samples.Group.StartAgentRun(message, phone, _samples.AgentOwner.TakeSnapshot(_samples.Configuration.Id), [], 0, Now)));
    }

    [Fact]
    public void RunTakesOnlyTheConfigurationOfItsGroup()
    {
        var other = _samples.AgentOwner.AddConfiguration("another agent", "google", "gemini-2.5-pro", null, null, null);

        Assert.Throws<ArgumentException>(() => _samples.Group.StartAgentRun(_samples.Prompt(), _samples.PhoneClient.Member,
            _samples.AgentOwner.TakeSnapshot(other.Id), [], 0, Now));
    }

    [Fact]
    public void RunWithoutConnectedDevicesStartsAndAnswersWithText()
    {
        var run = _samples.StartWith();
        run.ClearDomainEvents();

        run.Answer("no device is connected", new TokenUsage(20, 5), Now);

        Assert.Empty(run.ParticipantIds);
        Assert.Equal(AgentRunStatus.Completed, run.Status);
        Assert.Null(run.Plan);
        Assert.Equal(new TokenUsage(20, 5), run.TokenUsage);
        Assert.Equal("no device is connected", Assert.IsType<AgentRunCompletedDomainEvent>(Assert.Single(run.DomainEvents)).Answer);
    }

    [Fact]
    public void AnswerThatIsTooLongIsCutAndSaysSo()
    {
        var longest = new string('a', AgentRun.MaxAnswerLength);

        Assert.Equal(longest, AnswerTo(longest));
        Assert.Equal(longest + AgentRun.CutAnswer, AnswerTo(longest + "b"));

        string? AnswerTo(string text)
        {
            var run = _samples.Start();
            run.Answer(text, TokenUsage.None, Now);
            return Assert.IsType<AgentRunCompletedDomainEvent>(run.DomainEvents.Last()).Answer;
        }
    }

    [Fact]
    public void PlanNumbersTheStepsInTheOrderOfTheModel()
    {
        var run = _samples.Start();
        run.ClearDomainEvents();

        run.CreatePlan([
            _samples.Call("FileTools.ReadFile", ("path", "\"/a.txt\"")),
            _samples.Call("Notifications.Notify", ("message", "\"read: {{result:1}}\""))
        ], new TokenUsage(100, 10), Now);

        Assert.Equal(AgentRunStatus.AwaitingApproval, run.Status);
        Assert.Equal([1, 2], run.Plan!.Steps.Select(s => s.Number));
        Assert.All(run.Plan.Steps, s => Assert.Equal(PlanStepStatus.Pending, s.Status));
        Assert.Equal(2, run.Plan.Steps.Select(s => s.ToolCallId).Distinct().Count());
        Assert.Equal(_samples.LaptopClient.Tool("Notifications.Notify").ToolId, run.Plan.Steps[1].Call.ToolId);
        Assert.Equal(new TokenUsage(100, 10), run.TokenUsage);
        Assert.Equal(run.Plan.Id, Assert.IsType<ExecutionPlanCreatedDomainEvent>(Assert.Single(run.DomainEvents)).PlanId);
    }

    // a run whose template asks for a result nobody has would end with a hole in its answer
    [Theory]
    [InlineData(" read: {{result:1}} ", "read: {{result:1}}")]
    [InlineData("all done", "all done")]
    [InlineData("read: {{result:3}}", null)]
    [InlineData("read: {{result:0}}", null)]
    [InlineData("the notification gave {{result:2}}", null)]
    [InlineData(" ", null)]
    public void TemplateOfTheAnswerIsKeptOnlyWhenEveryResultInItWillExist(string template, string? kept)
    {
        var run = _samples.Start();

        run.CreatePlan([
            _samples.Call("FileTools.ReadFile", ("path", "\"/a.txt\"")),
            _samples.Call("Notifications.Notify", ("message", "\"hi\""))
        ], TokenUsage.None, Now, template);

        Assert.Equal(kept, run.Plan!.AnswerTemplate);
    }

    [Fact]
    public void TemplateOfTheAnswerThatIsTooLongIsNotKept()
    {
        var longest = new string('a', ExecutionPlan.MaxAnswerTemplateLength);

        Assert.Equal(longest, PlanWith(longest).AnswerTemplate);
        Assert.Null(PlanWith(longest + "a").AnswerTemplate);

        ExecutionPlan PlanWith(string template)
        {
            var run = _samples.Start();
            run.CreatePlan([_samples.Call("Network.Ping")], TokenUsage.None, Now, template);
            return run.Plan!;
        }
    }

    [Fact]
    public void PlanWithoutCallsCannotBeCreated()
    {
        var run = _samples.Start();

        AssertBroken<ExecutionPlanMustHaveCallsRule>(() => run.CreatePlan([], TokenUsage.None, Now));
        Assert.Equal(AgentRunStatus.PlanGenerating, run.Status);
    }

    // the author has to read every step before the approval
    [Fact]
    public void PlanHasAtMostFiftySteps()
    {
        var run = _samples.Start();
        List<ToolCall> Pings(int count) => Enumerable.Range(0, count).Select(_ => _samples.Call("Network.Ping")).ToList();

        AssertBroken<ExecutionPlanMustNotBeTooLongRule>(() => run.CreatePlan(Pings(51), TokenUsage.None, Now));
        run.CreatePlan(Pings(50), TokenUsage.None, Now);

        Assert.Equal(50, run.Plan!.Steps.Count);
    }

    [Fact]
    public void RunChecksEveryCallAgainAgainstTheCallsBeforeIt()
    {
        var run = _samples.Start();

        var rule = AssertBroken<ToolCallMustFollowRulesRule>(() => run.CreatePlan([
            _samples.Call("Battery.GetLevel"),
            _samples.Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"level {{result:2}}\""))
        ], TokenUsage.None, Now));

        // the call may use result 1 only, the second one is its own
        Assert.Contains("content", rule.Message);
        Assert.Contains("2", rule.Message);
        Assert.Null(run.Plan);
    }

    [Fact]
    public void RefusedCallNamesEachOfItsProblems()
    {
        var run = _samples.Start();

        var rule = AssertBroken<ToolCallMustFollowRulesRule>(() => run.CreatePlan([
            _samples.Call("FileTools.SaveFile", ("path", "\"a.txt\""))
        ], TokenUsage.None, Now));

        Assert.Contains("path", rule.Message);
        Assert.Contains("content", rule.Message);
    }

    [Fact]
    public void FailedGenerationKeepsTheReasonAndTakesNoPlan()
    {
        var run = _samples.Start();
        run.ClearDomainEvents();

        run.FailPlanGeneration("the model did not answer in time", null, Now);

        Assert.Equal(AgentRunStatus.PlanGenerationFailed, run.Status);
        Assert.Equal("the model did not answer in time", run.FailureReason);
        Assert.Equal(TokenUsage.None, run.TokenUsage);
        Assert.False(run.IsGeneratingPlan());
        var failed = Assert.IsType<PlanGenerationFailedDomainEvent>(Assert.Single(run.DomainEvents));
        Assert.Equal("the model did not answer in time", failed.Reason);
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.CreatePlan([_samples.Call("Network.Ping")], TokenUsage.None, Now));
    }

    [Fact]
    public void FailedGenerationCountsTheTokensItUsed()
    {
        var run = _samples.Start();

        run.FailPlanGeneration("the model provider failed", new TokenUsage(100, 10), Now);

        Assert.Equal(new TokenUsage(100, 10), run.TokenUsage);
    }

    [Fact]
    public void RunWithAPlanTakesNoAnswerAndNoFailureOfTheModel()
    {
        var run = _samples.Start();
        run.CreatePlan([_samples.Call("Network.Ping")], TokenUsage.None, Now);

        AssertBroken<AgentRunMustBeInStatusRule>(() => run.Answer("too late", TokenUsage.None, Now));
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.FailPlanGeneration("too late", null, Now));

        Assert.Equal((AgentRunStatus.AwaitingApproval, null), (run.Status, run.FailureReason));
    }

    [Fact]
    public void ApprovedPlanStartsWithItsFirstStep()
    {
        var run = _samples.Start();
        run.CreatePlan([_samples.Call("Network.Ping"), _samples.Call("Battery.GetLevel")], TokenUsage.None, Now);
        run.ClearDomainEvents();

        run.ApprovePlan(_samples.PhoneClient.Id, Now);

        Assert.Equal(AgentRunStatus.Executing, run.Status);
        Assert.IsType<ExecutionPlanApprovedDomainEvent>(run.DomainEvents.First());
        var ready = Assert.IsType<PlanStepReadyDomainEvent>(run.DomainEvents.Last());
        Assert.Equal(Step(run, 1).ToolCallId, ready.ToolCallId);
        Assert.True(run.CanRequestStep(ready.ToolCallId));
        Assert.False(run.CanRequestStep(Step(run, 2).ToolCallId));
    }

    [Fact]
    public void AuthorRejectsTheWholePlan()
    {
        var run = _samples.Start();
        run.CreatePlan([_samples.Call("Network.Ping"), _samples.Call("Battery.GetLevel")], TokenUsage.None, Now);
        run.ClearDomainEvents();

        run.RejectPlan(_samples.PhoneClient.Id, Now);

        Assert.Equal(AgentRunStatus.Rejected, run.Status);
        Assert.All(run.Plan!.Steps, s => Assert.Equal(PlanStepStatus.Cancelled, s.Status));
        Assert.Equal([(1, PlanStepStatus.Cancelled), (2, PlanStepStatus.Cancelled)],
            run.DomainEvents.OfType<PlanStepChangedDomainEvent>().Select(e => (e.Number, e.Status)));
        Assert.Equal(3, run.DomainEvents.Count);
        Assert.IsType<AgentRunRejectedDomainEvent>(run.DomainEvents.Last());
        Assert.False(run.CanRequestStep(Step(run, 1).ToolCallId));
    }

    [Fact]
    public void OnlyTheAuthorDecidesAndOnlyOnceAboutAReadyPlan()
    {
        var run = _samples.Start();

        AssertBroken<AgentRunMustBeInStatusRule>(() => run.ApprovePlan(_samples.PhoneClient.Id, Now));

        run.CreatePlan([_samples.Call("Network.Ping")], TokenUsage.None, Now);

        AssertBroken<OnlyAuthorCanDecideAboutPlanRule>(() => run.ApprovePlan(_samples.LaptopClient.Id, Now));
        AssertBroken<OnlyAuthorCanDecideAboutPlanRule>(() => run.RejectPlan(_samples.LaptopClient.Id, Now));

        run.ApprovePlan(_samples.PhoneClient.Id, Now);

        AssertBroken<AgentRunMustBeInStatusRule>(() => run.ApprovePlan(_samples.PhoneClient.Id, Now));
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.RejectPlan(_samples.PhoneClient.Id, Now));
    }

    // the third status, executing, is with the steps in AgentRunExecutionTests
    [Fact]
    public void AuthorCancelsAlsoBeforeThePlanAndBeforeTheDecision()
    {
        var planning = _samples.Start();
        planning.Cancel(_samples.PhoneClient.Id, _samples.Group.OwnerId, Now);

        Assert.Equal(AgentRunStatus.Cancelled, planning.Status);
        AssertBroken<AgentRunMustBeInStatusRule>(() => planning.CreatePlan([_samples.Call("Network.Ping")], TokenUsage.None, Now));

        var waiting = _samples.Start();
        waiting.CreatePlan([_samples.Call("Network.Ping")], TokenUsage.None, Now);
        waiting.Cancel(_samples.PhoneClient.Id, _samples.Group.OwnerId, Now);

        Assert.Equal(AgentRunStatus.Cancelled, waiting.Status);
        Assert.Equal(PlanStepStatus.Cancelled, Step(waiting, 1).Status);
        Assert.Null(Assert.IsType<AgentRunCancelledDomainEvent>(waiting.DomainEvents.Last()).InProgressToolCallId);
    }
}
