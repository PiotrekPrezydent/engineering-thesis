using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;
using static Dara.Modules.Groups.UnitTests.GroupsSamples;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Groups.UnitTests.MemberToolCalls;

// what a device may answer: a result of at most 256 KB of json, an error or a reason of at most 2000 characters
public class MemberToolCallTests
{
    private const int MaxResultBytes = 262144;
    private const int MaxReasonLength = 2000;

    private static readonly MemberId Phone = new(Guid.NewGuid());

    private static MemberToolCall NewCall() => MemberToolCall.Request(new MemberToolCallId(Guid.NewGuid()), new GroupId(Guid.NewGuid()), Phone, new AgentRunId(Guid.NewGuid()),
        new CalledTool(new InstallationId(Guid.NewGuid()), "FileTools.ReadFile", Text), [], Now);

    // json text of that many bytes with the quotes
    private static string ResultOf(int bytes) => $"\"{new string('a', bytes - 2)}\"";

    [Fact]
    public void ResultAtTheLimitIsTaken()
    {
        var call = NewCall();

        call.Complete(Phone, [Phone], ResultOf(MaxResultBytes), Now);

        Assert.Equal(MemberToolCallStatus.Completed, call.Status);
        Assert.Equal(MaxResultBytes, call.ResultJson!.Length);
    }

    [Fact]
    public void ResultAboveTheLimitIsRefusedAndTheCallStillWaits()
    {
        var call = NewCall();

        AssertBroken<ToolCallResultMustNotBeTooLargeRule>(() => call.Complete(Phone, [Phone], ResultOf(MaxResultBytes + 1), Now));
        // the limit is in bytes: half as many letters of two bytes are too many too
        AssertBroken<ToolCallResultMustNotBeTooLargeRule>(() => call.Complete(Phone, [Phone], $"\"{new string('ż', MaxResultBytes / 2)}\"", Now));

        Assert.True(call.IsWaiting);
    }

    [Theory]
    [InlineData("heads")]
    // half of a surrogate pair: no text that could go into the next call or the answer
    [InlineData("\"\\ud83d\"")]
    public void ResultThatIsNoJsonIsRefusedAndTheCallStillWaits(string result)
    {
        var call = NewCall();

        AssertBroken<ToolCallResultMustBeJsonRule>(() => call.Complete(Phone, [Phone], result, Now));

        Assert.True(call.IsWaiting);
    }

    [Fact]
    public void DeviceThatIsGoneFromTheGroupCannotAnswer()
    {
        var call = NewCall();

        AssertBroken<ExecutorMustBeInGroupRule>(() => call.Complete(Phone, [new MemberId(Guid.NewGuid())], "\"done\"", Now));
        AssertBroken<ExecutorMustBeInGroupRule>(() => call.Fail(Phone, [], "broken", Now));

        Assert.True(call.IsWaiting);
    }

    [Fact]
    public void FailureKeepsItsReasonAndNoResult()
    {
        var call = NewCall();

        call.Fail(Phone, [Phone], "file not found", Now);

        Assert.Equal((MemberToolCallStatus.Failed, "file not found", null), (call.Status, call.FailureReason, call.ResultJson));
        AssertBroken<ToolCallMustBeWaitingRule>(() => call.Complete(Phone, [Phone], "\"late\"", Now));
    }

    [Fact]
    public void TooLongErrorOrReasonIsRefusedAndTheCallStillWaits()
    {
        var call = NewCall();
        var tooLong = new string('e', MaxReasonLength + 1);

        AssertBroken<ToolCallReasonMustNotBeTooLongRule>(() => call.Fail(Phone, [Phone], tooLong, Now));
        AssertBroken<ToolCallReasonMustNotBeTooLongRule>(() => call.Reject(Phone, [Phone], tooLong, Now));
        Assert.True(call.IsWaiting);

        call.Reject(Phone, [Phone], tooLong[1..], Now);
        Assert.Equal(MaxReasonLength, call.FailureReason!.Length);
    }

    // a stranger learns nothing about the call, not even what is wrong with its answer
    [Fact]
    public void AnswerOfAnotherClientIsRefusedBeforeItIsRead()
    {
        AssertBroken<OnlyExecutorCanAnswerToolCallRule>(() => NewCall().Complete(new MemberId(Guid.NewGuid()), [Phone], "heads", Now));
    }
}
