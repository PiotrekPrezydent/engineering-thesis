using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.Events;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls.Events;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;
using static Dara.Modules.Groups.UnitTests.AgentRuns.RunSamples;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Groups.UnitTests.AgentRuns;

// a step: Pending -> Requested -> Completed, or Failed, Cancelled, as its tool call ends; the first failure stops the run
public class AgentRunExecutionTests
{
    private readonly RunSamples _samples = new();

    // the reason names the step, its function and what went wrong; the sentence around them may change
    private static void AssertStoppedBy(AgentRun run, int stepNumber, string functionName, string problem)
    {
        Assert.Equal(AgentRunStatus.Failed, run.Status);
        Assert.Contains($"{stepNumber} ({functionName})", run.FailureReason);
        Assert.Contains(problem, run.FailureReason);
    }

    [Fact]
    public void StepsRunOneByOneWithValuesFromEarlierResults()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient;
        var laptop = _samples.LaptopClient;

        var first = Request(run, 1)!;

        Assert.Equal((Step(run, 1).ToolCallId, run.GroupId, phone.Id, run.Id), (first.Id, first.GroupId, first.MemberId, first.AgentRunId!));
        Assert.Equal(phone.Tool("Battery.GetLevel").ToolId.InstallationId, first.Tool.InstallationId);
        Assert.Equal("Battery.GetLevel", first.Tool.MethodKey);
        Assert.Empty(first.Arguments);
        Assert.Equal(MemberToolCallStatus.Waiting, first.Status);
        Assert.Equal(PlanStepStatus.Requested, Step(run, 1).Status);
        Assert.Equal(PlanStepStatus.Requested, Assert.IsType<PlanStepChangedDomainEvent>(Assert.Single(run.DomainEvents)).Status);
        Assert.Equal(phone.Id, Assert.IsType<MemberToolCallRequestedDomainEvent>(Assert.Single(first.DomainEvents)).MemberId);

        run.ClearDomainEvents();
        Complete(run, first, "87");

        Assert.Equal("87", first.ResultJson);
        Assert.Equal(PlanStepStatus.Completed, Step(run, 1).Status);
        Assert.Equal(Step(run, 2).ToolCallId, Assert.IsType<PlanStepReadyDomainEvent>(run.DomainEvents.Last()).ToolCallId);

        var second = Request(run, 2, first)!;

        Assert.Equal(laptop.Id, second.MemberId);
        Assert.Equal([new ResolvedArgument("message", "\"battery 87%\"")], second.Arguments);

        // notify returns nothing
        Complete(run, second, null);
        Assert.Equal("null", second.ResultJson);

        var third = Request(run, 3, first, second)!;

        Assert.Equal([new ResolvedArgument("path", "\"/battery.txt\""), new ResolvedArgument("content", "\"level 87\"")], third.Arguments);

        run.ClearDomainEvents();
        Complete(run, third, "true");

        Assert.Equal(AgentRunStatus.Completed, run.Status);
        Assert.Null(Assert.IsType<AgentRunCompletedDomainEvent>(run.DomainEvents.Last()).Answer);
        Assert.DoesNotContain(run.DomainEvents, e => e is PlanStepReadyDomainEvent);
    }

    [Fact]
    public void WholeResultGoesOnAsItIsAndTextsKeepTheirLetters()
    {
        var run = _samples.ApprovedRun(
            _samples.Call("FileTools.ListFiles", ("folder", "\"/notes\"")),
            _samples.Call("FileTools.SendFiles", ("paths", "\"{{result:1}}\"")),
            _samples.Call("Notifications.Notify", ("message", "\"pliki: {{result:1}}, zażółć\"")));

        var list = Request(run, 1)!;
        Complete(run, list, "[\"/notes/a.txt\",\"/notes/b.txt\"]");
        var send = Request(run, 2, list)!;
        Complete(run, send, null);
        var notify = Request(run, 3, list, send)!;

        Assert.Equal("[\"/notes/a.txt\",\"/notes/b.txt\"]", Assert.Single(send.Arguments).Json);
        Assert.Equal("\"pliki: [\\\"/notes/a.txt\\\",\\\"/notes/b.txt\\\"], zażółć\"", Assert.Single(notify.Arguments).Json);
    }

    // a short argument may name the same big result many times
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void TextTooLongWithTheResultsInItStopsThePlan(int references, bool fits)
    {
        var run = _samples.ApprovedRun(
            _samples.Call("FileTools.ReadFile", ("path", "\"/notes.txt\"")),
            _samples.Call("FileTools.SaveFile", ("path", "\"/copy.txt\""),
                ("content", $"\"copy: {string.Concat(Enumerable.Repeat("{{result:1}}", references))}\"")));
        var read = Request(run, 1)!;
        Complete(run, read, $"\"{new string('a', 200_000)}\"");

        var save = Request(run, 2, read);

        Assert.Equal(fits, save is not null);
        Assert.Equal(fits ? AgentRunStatus.Executing : AgentRunStatus.Failed, run.Status);
        if (!fits)
            AssertStoppedBy(run, 2, "FileTools.SaveFile", "content must have at most 262144 characters");
    }

    [Fact]
    public void OnlyTheNextStepIsRequestedAndOneAtATime()
    {
        var run = _samples.ApprovedBatteryRun();

        AssertBroken<PlanStepMustBeNextRule>(() => Request(run, 2));

        Request(run, 1);

        Assert.False(run.CanRequestStep(Step(run, 1).ToolCallId));
        Assert.False(run.CanRequestStep(Step(run, 2).ToolCallId));
        AssertBroken<PlanMustHaveNoStepInProgressRule>(() => Request(run, 1));
        AssertBroken<PlanMustHaveNoStepInProgressRule>(() => Request(run, 2));
        AssertBroken<PlanStepMustExistRule>(() =>
            run.RequestStep(new MemberToolCallId(Guid.NewGuid()), new Dictionary<MemberToolCallId, string>(), Now));
    }

    [Fact]
    public void ResultOfAWrongTypeFailsTheStepAndCancelsTheRest()
    {
        var run = _samples.ApprovedBatteryRun();
        var call = Request(run, 1)!;
        run.ClearDomainEvents();

        Complete(run, call, "\"high\"");

        Assert.Equal(MemberToolCallStatus.Failed, call.Status);
        Assert.Null(call.ResultJson);
        Assert.Contains("must be an integer", call.FailureReason);
        Assert.Equal((call.Id, MemberToolCallStatus.Failed, call.FailureReason),
            call.DomainEvents.OfType<MemberToolCallEndedDomainEvent>().Select(e => (e.ToolCallId, e.Status, e.FailureReason)).Single());
        Assert.Equal(PlanStepStatus.Failed, Step(run, 1).Status);
        Assert.Equal([PlanStepStatus.Cancelled, PlanStepStatus.Cancelled], new[] { Step(run, 2).Status, Step(run, 3).Status });
        AssertStoppedBy(run, 1, "Battery.GetLevel", "must be an integer");
        Assert.Equal(run.FailureReason, Assert.IsType<AgentRunFailedDomainEvent>(run.DomainEvents.Last()).Reason);
        Assert.Equal(3, run.DomainEvents.OfType<PlanStepChangedDomainEvent>().Count());
    }

    [Fact]
    public void RejectedStepStopsThePlan()
    {
        var run = _samples.ApprovedBatteryRun();
        var call = Request(run, 1)!;

        call.Reject(_samples.PhoneClient.Id, [_samples.PhoneClient.Id], "the function is not available now", Now);
        End(run, call);

        Assert.Equal(MemberToolCallStatus.Rejected, call.Status);
        Assert.Equal("the function is not available now", call.FailureReason);
        AssertStoppedBy(run, 1, "Battery.GetLevel", "the function is not available now");
        Assert.Equal(PlanStepStatus.Cancelled, Step(run, 3).Status);
        Assert.False(run.CanRequestStep(Step(run, 2).ToolCallId));
        AssertBroken<AgentRunMustBeInStatusRule>(() => Request(run, 2));
    }

    [Fact]
    public void ValueFilledFromResultsThatDoesNotFitFailsTheStepWithoutACall()
    {
        var run = _samples.ApprovedRun(
            _samples.Call("FileTools.ReadFile", ("path", "\"/long.txt\"")),
            _samples.Call("Notifications.Notify", ("message", "\"file: {{result:1}}\"")));
        var read = Request(run, 1)!;
        Complete(run, read, $"\"{new string('a', 200)}\"");

        var notify = Request(run, 2, read);

        Assert.Null(notify);
        Assert.Equal(PlanStepStatus.Failed, Step(run, 2).Status);
        AssertStoppedBy(run, 2, "Notifications.Notify", "message must have at most 200 characters");
    }

    [Fact]
    public void TimeOutStopsThePlanAndARepeatedEndOfAStepChangesNothing()
    {
        var run = _samples.ApprovedBatteryRun();
        var first = Request(run, 1)!;
        Complete(run, first, "40");
        run.ClearDomainEvents();

        End(run, first);

        Assert.Equal(PlanStepStatus.Completed, Step(run, 1).Status);
        Assert.Empty(run.DomainEvents);

        var second = Request(run, 2, first)!;
        second.TimeOut(Now);
        End(run, second);

        Assert.Equal(MemberToolCallStatus.TimedOut, second.Status);
        Assert.Equal(PlanStepStatus.Failed, Step(run, 2).Status);
        Assert.Equal(PlanStepStatus.Cancelled, Step(run, 3).Status);
        AssertStoppedBy(run, 2, "Notifications.Notify", second.FailureReason!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void CallThatEndsWithoutAReasonStillStopsThePlanWithOne(string? reason)
    {
        var run = _samples.ApprovedBatteryRun();
        var call = Request(run, 1)!;

        call.Fail(_samples.PhoneClient.Id, [_samples.PhoneClient.Id], reason, Now);
        End(run, call);

        Assert.False(string.IsNullOrWhiteSpace(call.FailureReason));
        AssertStoppedBy(run, 1, "Battery.GetLevel", call.FailureReason);
    }

    [Fact]
    public void OnlyTheExecutorAnswersTheCall()
    {
        var call = Request(_samples.ApprovedBatteryRun(), 1)!;
        var laptop = _samples.LaptopClient.Id;

        AssertBroken<OnlyExecutorCanAnswerToolCallRule>(() => call.Complete(laptop, [laptop], "10", Now));
        AssertBroken<OnlyExecutorCanAnswerToolCallRule>(() => call.Fail(laptop, [laptop], "no", Now));
        AssertBroken<OnlyExecutorCanAnswerToolCallRule>(() => call.Reject(laptop, [laptop], "no", Now));

        Assert.Equal(MemberToolCallStatus.Waiting, call.Status);
    }

    [Fact]
    public void SecondAnswerIsRefused()
    {
        var call = Request(_samples.ApprovedBatteryRun(), 1)!;
        var phone = _samples.PhoneClient.Id;

        call.Complete(phone, [phone], "10", Now);

        AssertBroken<ToolCallMustBeWaitingRule>(() => call.Complete(phone, [phone], "20", Now));
        AssertBroken<ToolCallMustBeWaitingRule>(() => call.Fail(phone, [phone], "late error", Now));
        AssertBroken<ToolCallMustBeWaitingRule>(() => call.TimeOut(Now));
        AssertBroken<ToolCallMustBeWaitingRule>(() => call.Cancel(Now));
        Assert.Equal((MemberToolCallStatus.Completed, "10"), (call.Status, call.ResultJson));
    }

    [Fact]
    public void AuthorCancelsAndTheLateResultOfTheCallInProgressIsRefused()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient.Id;
        var call = Request(run, 1)!;

        AssertBroken<OnlyAuthorOrGroupOwnerCanCancelRunRule>(() => run.Cancel(_samples.LaptopClient.Id, _samples.Group.OwnerId, Now));

        run.ClearDomainEvents();
        run.Cancel(phone, _samples.Group.OwnerId, Now);

        Assert.Equal(AgentRunStatus.Cancelled, run.Status);
        Assert.Equal(PlanStepStatus.Requested, Step(run, 1).Status);
        Assert.Equal([PlanStepStatus.Cancelled, PlanStepStatus.Cancelled], new[] { Step(run, 2).Status, Step(run, 3).Status });
        Assert.Equal(call.Id, Assert.IsType<AgentRunCancelledDomainEvent>(run.DomainEvents.Last()).InProgressToolCallId);
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.Cancel(phone, _samples.Group.OwnerId, Now));

        run.ClearDomainEvents();
        call.Cancel(Now);
        End(run, call);

        AssertBroken<ToolCallMustBeWaitingRule>(() => call.Complete(phone, [phone], "33", Now));
        Assert.Equal(PlanStepStatus.Cancelled, Step(run, 1).Status);
        Assert.Equal(AgentRunStatus.Cancelled, run.Status);
        Assert.IsType<PlanStepChangedDomainEvent>(Assert.Single(run.DomainEvents));
    }
}
