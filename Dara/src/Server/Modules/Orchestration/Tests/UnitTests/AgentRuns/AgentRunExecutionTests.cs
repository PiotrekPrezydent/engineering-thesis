using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using static Dara.Server.Modules.Orchestration.UnitTests.AgentRuns.RunSamples;
using static Dara.Server.Modules.Orchestration.UnitTests.OrchestrationSamples;

namespace Dara.Server.Modules.Orchestration.UnitTests.AgentRuns;

// a step: Pending -> Sent -> Running -> Completed, or Failed, TimedOut, Cancelled; the first failure stops the run
public class AgentRunExecutionTests
{
    private readonly RunSamples _samples = new();

    private AgentRun ApprovedRun(params ToolCall[] calls)
    {
        var run = _samples.Start();
        run.CreatePlan(calls);
        run.ApprovePlan(_samples.PhoneClient.Id);
        run.ClearDomainEvents();
        return run;
    }

    [Fact]
    public void StepsRunOneByOneWithValuesFromEarlierResults()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient;
        var laptop = _samples.LaptopClient;

        var first = run.SendStep(Step(run, 1).Id)!;
        Assert.Equal((run.Id, Step(run, 1).Id, phone.Id, phone.Tool("Battery.GetLevel").ToolId, "Battery.GetLevel"),
            (first.AgentRunId, first.StepId, first.ClientId, first.ToolId, first.FunctionName));
        Assert.Empty(first.Arguments);
        Assert.Equal(PlanStepStatus.Sent, Step(run, 1).Status);
        Assert.NotNull(Step(run, 1).SentAt);
        Assert.Equal(PlanStepStatus.Sent, Assert.IsType<PlanStepChangedDomainEvent>(run.DomainEvents.First()).Status);
        Assert.Same(first, Assert.IsType<PlanStepSentDomainEvent>(run.DomainEvents.Last()).Dispatch);

        run.AcknowledgeStep(first.StepId, phone.Id);
        Assert.Equal(PlanStepStatus.Running, Step(run, 1).Status);

        run.ClearDomainEvents();
        run.CompleteStep(first.StepId, phone.Id, "87");
        Assert.Equal(PlanStepStatus.Completed, Step(run, 1).Status);
        Assert.Equal("87", Step(run, 1).ResultJson);
        Assert.Equal(Step(run, 2).Id, Assert.IsType<PlanStepReadyDomainEvent>(run.DomainEvents.Last()).StepId);

        var second = run.SendStep(Step(run, 2).Id)!;
        Assert.Equal(laptop.Id, second.ClientId);
        Assert.Equal([new ResolvedArgument("message", "\"battery 87%\"")], second.Arguments);
        Assert.Equal(second.Arguments, Step(run, 2).SentArguments);
        run.AcknowledgeStep(second.StepId, laptop.Id);

        // notify returns nothing
        run.CompleteStep(second.StepId, laptop.Id, null);
        Assert.Equal("null", Step(run, 2).ResultJson);

        var third = run.SendStep(Step(run, 3).Id)!;
        Assert.Equal([new ResolvedArgument("path", "\"/battery.txt\""), new ResolvedArgument("content", "\"level 87\"")], third.Arguments);

        run.ClearDomainEvents();
        run.CompleteStep(third.StepId, phone.Id, "true");

        Assert.Equal(AgentRunStatus.Completed, run.Status);
        Assert.NotNull(run.EndedAt);
        Assert.IsType<AgentRunCompletedDomainEvent>(run.DomainEvents.Last());
        Assert.DoesNotContain(run.DomainEvents, e => e is PlanStepReadyDomainEvent);
    }

    [Fact]
    public void WholeResultGoesOnAsItIsAndTextsKeepTheirLetters()
    {
        var run = ApprovedRun(
            _samples.Call("FileTools.ListFiles", ("folder", "\"/notes\"")),
            _samples.Call("FileTools.SendFiles", ("paths", "\"{{result:1}}\"")),
            _samples.Call("Notifications.Notify", ("message", "\"pliki: {{result:1}}, zażółć\"")));
        var laptop = _samples.LaptopClient.Id;

        run.SendStep(Step(run, 1).Id);
        run.CompleteStep(Step(run, 1).Id, laptop, "[\"/notes/a.txt\",\"/notes/b.txt\"]");
        var send = run.SendStep(Step(run, 2).Id)!;
        run.CompleteStep(Step(run, 2).Id, laptop, null);
        var notify = run.SendStep(Step(run, 3).Id)!;

        Assert.Equal("[\"/notes/a.txt\",\"/notes/b.txt\"]", Assert.Single(send.Arguments).Json);
        Assert.Equal("\"pliki: [\\\"/notes/a.txt\\\",\\\"/notes/b.txt\\\"], zażółć\"", Assert.Single(notify.Arguments).Json);
    }

    [Fact]
    public void OnlyTheNextStepIsSentAndOneAtATime()
    {
        var run = _samples.ApprovedBatteryRun();

        AssertBroken<PlanStepMustBeNextRule>(() => run.SendStep(Step(run, 2).Id));

        run.SendStep(Step(run, 1).Id);
        Assert.False(run.CanSendStep(Step(run, 1).Id));
        Assert.False(run.CanSendStep(Step(run, 2).Id));
        AssertBroken<PlanMustHaveNoStepInProgressRule>(() => run.SendStep(Step(run, 1).Id));
        AssertBroken<PlanMustHaveNoStepInProgressRule>(() => run.SendStep(Step(run, 2).Id));
        AssertBroken<PlanStepMustExistRule>(() => run.SendStep(new PlanStepId(Guid.NewGuid())));
    }

    [Fact]
    public void ResultBeforeTheAckEndsTheStepAndTheLateAckChangesNothing()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient.Id;
        var step = Step(run, 1);
        run.SendStep(step.Id);

        run.CompleteStep(step.Id, phone, "50");
        var version = run.Version;
        run.ClearDomainEvents();
        run.AcknowledgeStep(step.Id, phone);

        Assert.Equal(PlanStepStatus.Completed, step.Status);
        Assert.Equal(version, run.Version);
        Assert.Empty(run.DomainEvents);
    }

    [Fact]
    public void AckForAStepNotSentIsRefused()
    {
        var run = _samples.ApprovedBatteryRun();

        AssertBroken<PlanStepMustBeSentRule>(() => run.AcknowledgeStep(Step(run, 1).Id, _samples.PhoneClient.Id));
    }

    [Fact]
    public void ResultOfAWrongTypeFailsTheStepAndCancelsTheRest()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient.Id;
        run.SendStep(Step(run, 1).Id);
        run.ClearDomainEvents();

        run.CompleteStep(Step(run, 1).Id, phone, "\"high\"");

        Assert.Equal(PlanStepStatus.Failed, Step(run, 1).Status);
        Assert.Equal("the result does not fit the return type: result must be an integer", Step(run, 1).FailureReason);
        Assert.Equal([PlanStepStatus.Cancelled, PlanStepStatus.Cancelled], new[] { Step(run, 2).Status, Step(run, 3).Status });
        Assert.Equal(AgentRunStatus.Failed, run.Status);
        Assert.Equal("step 1 (Battery.GetLevel) Failed: the result does not fit the return type: result must be an integer",
            run.FailureReason);
        Assert.Equal(run.FailureReason, Assert.IsType<AgentRunFailedDomainEvent>(run.DomainEvents.Last()).Reason);
        Assert.Equal(3, run.DomainEvents.OfType<PlanStepChangedDomainEvent>().Count());
    }

    [Fact]
    public void RejectedStepStopsThePlan()
    {
        var run = _samples.ApprovedBatteryRun();
        run.SendStep(Step(run, 1).Id);

        run.FailStep(Step(run, 1).Id, _samples.PhoneClient.Id, "the function is not available now");

        Assert.Equal(AgentRunStatus.Failed, run.Status);
        Assert.Equal("the function is not available now", Step(run, 1).FailureReason);
        Assert.Equal(PlanStepStatus.Cancelled, Step(run, 3).Status);
        Assert.False(run.CanSendStep(Step(run, 2).Id));
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.SendStep(Step(run, 2).Id));
    }

    [Fact]
    public void ValueFilledFromResultsThatDoesNotFitFailsTheStepWithoutSendingIt()
    {
        var run = ApprovedRun(
            _samples.Call("FileTools.ReadFile", ("path", "\"/long.txt\"")),
            _samples.Call("Notifications.Notify", ("message", "\"file: {{result:1}}\"")));
        run.SendStep(Step(run, 1).Id);
        run.CompleteStep(Step(run, 1).Id, _samples.PhoneClient.Id, $"\"{new string('a', 200)}\"");
        run.ClearDomainEvents();

        var dispatch = run.SendStep(Step(run, 2).Id);

        Assert.Null(dispatch);
        Assert.Equal(PlanStepStatus.Failed, Step(run, 2).Status);
        Assert.Null(Step(run, 2).SentArguments);
        Assert.Equal("values filled from results do not fit: message must have at most 200 characters", Step(run, 2).FailureReason);
        Assert.Equal(AgentRunStatus.Failed, run.Status);
        Assert.DoesNotContain(run.DomainEvents, e => e is PlanStepSentDomainEvent);
    }

    [Fact]
    public void TimeOutStopsThePlanAndATimeOutOfAnEndedStepChangesNothing()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient.Id;
        run.SendStep(Step(run, 1).Id);
        run.CompleteStep(Step(run, 1).Id, phone, "40");

        run.TimeOutStep(Step(run, 1).Id);
        Assert.Equal(PlanStepStatus.Completed, Step(run, 1).Status);

        run.SendStep(Step(run, 2).Id);
        run.AcknowledgeStep(Step(run, 2).Id, _samples.LaptopClient.Id);
        run.TimeOutStep(Step(run, 2).Id);

        Assert.Equal(PlanStepStatus.TimedOut, Step(run, 2).Status);
        Assert.Equal(PlanStepStatus.Cancelled, Step(run, 3).Status);
        Assert.Equal(AgentRunStatus.Failed, run.Status);
        Assert.StartsWith("step 2 (Notifications.Notify) TimedOut", run.FailureReason);
    }

    [Fact]
    public void OnlyTheClientOfTheStepAnswersForIt()
    {
        var run = _samples.ApprovedBatteryRun();
        var laptop = _samples.LaptopClient.Id;
        var step = Step(run, 1);
        run.SendStep(step.Id);

        AssertBroken<ResultMustComeFromStepParticipantRule>(() => run.AcknowledgeStep(step.Id, laptop));
        AssertBroken<ResultMustComeFromStepParticipantRule>(() => run.CompleteStep(step.Id, laptop, "10"));
        AssertBroken<ResultMustComeFromStepParticipantRule>(() => run.FailStep(step.Id, laptop, "no"));
        Assert.Equal(PlanStepStatus.Sent, step.Status);
    }

    [Fact]
    public void SecondAnswerAndAnAnswerForAStepNotSentAreRefused()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient.Id;
        var step = Step(run, 1);

        AssertBroken<PlanStepMustBeWaitingForResultRule>(() => run.CompleteStep(step.Id, phone, "10"));

        run.SendStep(step.Id);
        run.CompleteStep(step.Id, phone, "10");

        AssertBroken<PlanStepMustBeWaitingForResultRule>(() => run.CompleteStep(step.Id, phone, "20"));
        AssertBroken<PlanStepMustBeWaitingForResultRule>(() => run.FailStep(step.Id, phone, "late error"));
        Assert.Equal("10", step.ResultJson);
    }

    [Fact]
    public void AuthorCancelsAndTheLateResultOfTheStepInProgressIsRecorded()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient.Id;
        var step = Step(run, 1);
        run.SendStep(step.Id);
        run.AcknowledgeStep(step.Id, phone);

        AssertBroken<OnlyAuthorCanDecideAboutPlanRule>(() => run.Cancel(_samples.LaptopClient.Id));
        run.ClearDomainEvents();
        run.Cancel(phone);

        Assert.Equal(AgentRunStatus.Cancelled, run.Status);
        Assert.Equal(PlanStepStatus.Running, step.Status);
        Assert.Equal([PlanStepStatus.Cancelled, PlanStepStatus.Cancelled], new[] { Step(run, 2).Status, Step(run, 3).Status });
        Assert.IsType<AgentRunCancelledDomainEvent>(run.DomainEvents.Last());
        AssertBroken<AgentRunMustBeInStatusRule>(() => run.Cancel(phone));

        run.ClearDomainEvents();
        run.CompleteStep(step.Id, phone, "33");

        Assert.Equal(PlanStepStatus.Completed, step.Status);
        Assert.Equal(AgentRunStatus.Cancelled, run.Status);
        Assert.IsType<PlanStepChangedDomainEvent>(Assert.Single(run.DomainEvents));
    }

    [Fact]
    public void RunFindsTheStepInProgressOfAClient()
    {
        var run = _samples.ApprovedBatteryRun();
        Assert.Null(run.FindStepInProgressOf(_samples.PhoneClient.Id));

        run.SendStep(Step(run, 1).Id);

        Assert.Equal(Step(run, 1), run.FindStepInProgressOf(_samples.PhoneClient.Id));
        Assert.Null(run.FindStepInProgressOf(_samples.LaptopClient.Id));
    }

    [Fact]
    public void EveryChangeOfAStepRaisesTheVersion()
    {
        var run = _samples.ApprovedBatteryRun();
        var phone = _samples.PhoneClient.Id;
        var version = run.Version;

        run.SendStep(Step(run, 1).Id);
        Assert.Equal(version + 1, run.Version);

        run.AcknowledgeStep(Step(run, 1).Id, phone);
        Assert.Equal(version + 2, run.Version);

        run.AcknowledgeStep(Step(run, 1).Id, phone);
        Assert.Equal(version + 2, run.Version);

        run.CompleteStep(Step(run, 1).Id, phone, "10");
        Assert.Equal(version + 3, run.Version);
    }
}
