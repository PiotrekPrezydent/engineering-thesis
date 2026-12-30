using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages;
using static Dara.Modules.Groups.UnitTests.AgentRuns.RunSamples;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Groups.UnitTests.AgentRuns;

// when a run and the calls of its devices began and ended, as the owner of the group reads it later; every stage of a test has
// its own minute
public class AgentRunTimesTests
{
    private readonly RunSamples _samples = new();

    private static DateTime Minute(int minute) => Now.AddMinutes(minute);

    [Fact]
    public void EveryStageOfARunKeepsItsTime()
    {
        var prompt = _samples.Group.SendMessage(_samples.PhoneClient.Member, MessageChannel.Agent, "ping", Minute(1));
        var run = _samples.Group.StartAgentRun(prompt, _samples.PhoneClient.Member, _samples.AgentOwner.TakeSnapshot(_samples.Configuration.Id),
            [_samples.PhoneClient.Snapshot], 0, Minute(2));
        run.CreatePlan([_samples.Call("Network.Ping"), _samples.Call("Battery.GetLevel")], TokenUsage.None, Minute(3));
        run.ApprovePlan(_samples.PhoneClient.Id, Minute(4));
        var first = run.RequestStep(Step(run, 1).ToolCallId, new Dictionary<MemberToolCallId, string>(), Minute(5))!;
        first.Complete(first.MemberId, [first.MemberId], true, null, null, Minute(6));
        run.EndStep(first.Id, first.Status, null, Minute(7));

        Assert.Equal((Minute(1), Minute(2), Minute(3), Minute(4)), (prompt.SentAt, run.StartedAt, run.PlanCreatedAt!.Value, run.DecidedAt!.Value));
        Assert.Equal((Minute(5), Minute(6)), (first.CreatedAt, first.EndedAt!.Value));
        Assert.Null(run.EndedAt);

        var second = run.RequestStep(Step(run, 2).ToolCallId, new Dictionary<MemberToolCallId, string>(), Minute(8))!;
        Assert.Null(second.EndedAt);
        second.Complete(second.MemberId, [second.MemberId], true, "87", null, Minute(9));
        run.EndStep(second.Id, second.Status, null, Minute(10));

        Assert.Equal((Minute(2), Minute(4), Minute(10)), (run.StartedAt, run.DecidedAt!.Value, run.EndedAt!.Value));
    }

    [Fact]
    public void RunAnsweredWithTextEndsWithTheAnswer()
    {
        var run = _samples.Start();

        run.Answer("hello", TokenUsage.None, Minute(1));

        Assert.Equal((Now, Minute(1)), (run.StartedAt, run.EndedAt!.Value));
        Assert.Null(run.PlanCreatedAt);
    }

    [Fact]
    public void RunWithoutAPlanEndsWithTheFailure()
    {
        var run = _samples.Start();

        run.FailPlanGeneration("no key", null, Minute(1));

        Assert.Equal(Minute(1), run.EndedAt);
        Assert.Null(run.PlanCreatedAt);
    }

    [Fact]
    public void RejectedRunEndsWithTheDecision()
    {
        var run = _samples.Start();
        run.CreatePlan([_samples.Call("Network.Ping")], TokenUsage.None, Now);

        run.RejectPlan(_samples.PhoneClient.Id, Minute(1));

        Assert.Equal((Minute(1), Minute(1)), (run.DecidedAt!.Value, run.EndedAt!.Value));
    }

    [Fact]
    public void RunEndsWhenItsStepFails()
    {
        var run = _samples.ApprovedRun(_samples.Call("Network.Ping"));
        var call = Request(run, 1)!;

        run.EndStep(call.Id, MemberToolCallStatus.TimedOut, null, Minute(1));

        Assert.Equal(Minute(1), run.EndedAt);
    }

    [Fact]
    public void RunEndsWhenAResultDoesNotFitTheNextStep()
    {
        var run = _samples.ApprovedRun(_samples.Call("FileTools.ReadFile", ("path", "\"/a.txt\"")),
            _samples.Call("Notifications.Notify", ("message", "\"file: {{result:1}}\"")));
        var call = Request(run, 1)!;
        Complete(run, call, $"\"{new string('a', 200)}\"");

        Assert.Null(run.RequestStep(Step(run, 2).ToolCallId, new Dictionary<MemberToolCallId, string> { [call.Id] = call.ResultJson! }, Minute(1)));

        Assert.Equal(Minute(1), run.EndedAt);
    }

    [Fact]
    public void StoppedRunEndsOnceAndKeepsItsFirstEnd()
    {
        var cancelled = _samples.Start();
        var aborted = _samples.Start();

        cancelled.Cancel(_samples.PhoneClient.Id, _samples.PhoneClient.Id, Minute(1));
        aborted.Abort("the group was deleted", Minute(1));
        cancelled.Abort("the group was deleted", Minute(2));
        aborted.Abort("again", Minute(2));

        Assert.Equal((Minute(1), Minute(1)), (cancelled.EndedAt!.Value, aborted.EndedAt!.Value));
    }

    [Theory]
    [InlineData(MemberToolCallStatus.Failed)]
    [InlineData(MemberToolCallStatus.Rejected)]
    [InlineData(MemberToolCallStatus.TimedOut)]
    [InlineData(MemberToolCallStatus.Cancelled)]
    public void CallWithoutAResultKeepsTheTimeOfItsEnd(MemberToolCallStatus status)
    {
        var call = Request(_samples.ApprovedRun(_samples.Call("Network.Ping")), 1)!;

        switch (status)
        {
            case MemberToolCallStatus.Failed: call.Complete(call.MemberId, [call.MemberId], false, null, "broken", Minute(1)); break;
            case MemberToolCallStatus.Rejected: call.Reject(call.MemberId, [call.MemberId], "off", Minute(1)); break;
            case MemberToolCallStatus.TimedOut: call.TimeOut(Minute(1)); break;
            default: call.Cancel(Minute(1)); break;
        }

        Assert.Equal((status, Now, Minute(1)), (call.Status, call.CreatedAt, call.EndedAt!.Value));
    }
}
