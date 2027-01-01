using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls.Events;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

namespace Dara.Modules.Groups.Domain.MemberToolCalls;

// one method one device is asked to run; waiting calls of a member are its inbox, and every call ends exactly once
public class MemberToolCall : Entity, IAggregateRoot
{
    public MemberToolCallId Id { get; private set; }

    public GroupId GroupId { get; private set; }

    // the executor, only it answers
    public MemberId MemberId { get; private set; }

    // the run whose plan has the call
    public AgentRunId AgentRunId { get; private set; }

    public CalledTool Tool { get; private set; }

    public IReadOnlyList<ResolvedArgument> Arguments { get; private set; }

    public MemberToolCallStatus Status { get; private set; }

    // only for a completed call, json null for a method without a result
    public string? ResultJson { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? EndedAt { get; private set; }

    // commands of the server check it first, a call that ended in the meantime is no error for them
    public bool IsWaiting => Status == MemberToolCallStatus.Waiting;

    // ef core fills the properties
#pragma warning disable CS8618
    private MemberToolCall() { }
#pragma warning restore CS8618

    private MemberToolCall(MemberToolCallId id, GroupId groupId, MemberId memberId, AgentRunId agentRunId, CalledTool tool,
        IReadOnlyList<ResolvedArgument> arguments, DateTime now)
    {
        Id = id;
        GroupId = groupId;
        MemberId = memberId;
        AgentRunId = agentRunId;
        Tool = tool;
        Arguments = arguments.ToList();
        Status = MemberToolCallStatus.Waiting;
        CreatedAt = now;

        AddDomainEvent(new MemberToolCallRequestedDomainEvent(Id, GroupId, MemberId, AgentRunId));
    }

    // only a run requests a call; the id comes from the plan, so a repeated command cannot make a second one
    internal static MemberToolCall Request(MemberToolCallId id, GroupId groupId, MemberId memberId, AgentRunId agentRunId, CalledTool tool,
        IReadOnlyList<ResolvedArgument> arguments, DateTime now)
    {
        return new MemberToolCall(id, groupId, memberId, agentRunId, tool, arguments, now);
    }

    // the executor ran the method; memberIds: who is in the group now
    public void Complete(MemberId executorId, IReadOnlyCollection<MemberId> memberIds, string? resultJson, DateTime now)
    {
        CheckAnswer(executorId, memberIds);
        CheckRule(new ToolCallResultMustNotBeTooLargeRule(resultJson));
        CheckRule(new ToolCallResultMustBeJsonRule(resultJson));

        // a method without a result answers with nothing
        var result = resultJson ?? "null";

        // a device cannot return a value its method type does not allow
        if (Tool.Returns?.Validate(result) is { Count: > 0 } problems)
        {
            End(MemberToolCallStatus.Failed,
                $"the result does not fit the return type: {string.Join("; ", problems.Select(p => ToolCallRules.WithName("result", p)))}", now);
            return;
        }

        ResultJson = result;
        End(MemberToolCallStatus.Completed, reason: null, now);
    }

    // the method ran and threw
    public void Fail(MemberId executorId, IReadOnlyCollection<MemberId> memberIds, string? reason, DateTime now)
    {
        CheckAnswer(executorId, memberIds);
        CheckRule(new ToolCallReasonMustNotBeTooLongRule(reason));

        End(MemberToolCallStatus.Failed, ReasonOrUnknown(reason), now);
    }

    // the executor ran nothing, for example the method was disabled in the meantime
    public void Reject(MemberId executorId, IReadOnlyCollection<MemberId> memberIds, string reason, DateTime now)
    {
        CheckAnswer(executorId, memberIds);
        CheckRule(new ToolCallReasonMustNotBeTooLongRule(reason));

        End(MemberToolCallStatus.Rejected, ReasonOrUnknown(reason), now);
    }

    public void TimeOut(DateTime now)
    {
        CheckRule(new ToolCallMustBeWaitingRule(Status));

        End(MemberToolCallStatus.TimedOut, "the device did not answer in time", now);
    }

    // the device may have started already, its late result is refused
    public void Cancel(DateTime now)
    {
        CheckRule(new ToolCallMustBeWaitingRule(Status));

        End(MemberToolCallStatus.Cancelled, reason: null, now);
    }

    // the executor goes first, another client learns nothing about the call
    private void CheckAnswer(MemberId executorId, IReadOnlyCollection<MemberId> memberIds)
    {
        CheckRule(new OnlyExecutorCanAnswerToolCallRule(MemberId, executorId));
        CheckRule(new ToolCallMustBeWaitingRule(Status));
        CheckRule(new ExecutorMustBeInGroupRule(executorId, memberIds));
    }

    private void End(MemberToolCallStatus status, string? reason, DateTime now)
    {
        Status = status;
        FailureReason = reason;
        EndedAt = now;

        AddDomainEvent(new MemberToolCallEndedDomainEvent(Id, GroupId, MemberId, AgentRunId, Status, FailureReason));
    }

    private static string ReasonOrUnknown(string? reason)
    {
        return string.IsNullOrWhiteSpace(reason) ? "unknown" : reason.Trim();
    }
}
