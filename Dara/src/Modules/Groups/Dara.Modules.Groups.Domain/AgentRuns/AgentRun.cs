using Dara.Modules.Groups.Domain.AgentRuns.Events;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns;

// one prompt to an answer, or to a plan the author approves and its steps one by one, on the configuration and tools frozen at
// the start; the run keeps the order of the steps, what a device did with one is in its tool call
public class AgentRun : Entity, IAggregateRoot
{
    public const string GroupWasDeleted = "the group was deleted";

    // every member of the group gets the answer as one message, and an own model server can send megabytes
    public const int MaxAnswerLength = 16_000;
    public const string CutAnswer = "... (the answer was longer)";

    private const string StoppedByGroupOwner = "the owner of the group stopped the run";

    public AgentRunId Id { get; private set; }

    public GroupId GroupId { get; private set; }

    // the message with the prompt never changes, so its text is not copied
    public GroupMessageId MessageId { get; private set; }

    public MemberId AuthorId { get; private set; }

    public string AuthorName { get; private set; }

    public AgentConfigurationSnapshot Configuration { get; private set; }

    public GroupSnapshot Group { get; private set; }

    public AgentRunStatus Status { get; private set; }

    public string? FailureReason { get; private set; }

    // null until the model made a plan, and for good when it answered with text
    public ExecutionPlan? Plan { get; private set; }

    public TokenUsage TokenUsage { get; private set; }

    public DateTime StartedAt { get; private set; }

    // this and the time of the decision are read in sql by the measurements, nothing in the module reads them
    public DateTime? PlanCreatedAt { get; private set; }

    public DateTime? DecidedAt { get; private set; }

    public DateTime? EndedAt { get; private set; }

    // members whose tools the run could use, each once
    public IReadOnlyList<MemberId> ParticipantIds => Group.Members.Select(m => m.MemberId).ToList();

    // ef core fills the properties
#pragma warning disable CS8618
    private AgentRun() { }
#pragma warning restore CS8618

    private AgentRun(GroupId groupId, GroupMessageId messageId, Member author, AgentConfigurationSnapshot configuration, GroupSnapshot group,
        DateTime now)
    {
        Id = new AgentRunId(Guid.NewGuid());
        GroupId = groupId;
        MessageId = messageId;
        AuthorId = author.Id;
        AuthorName = author.Name;
        Configuration = configuration;
        Group = group;
        Status = AgentRunStatus.PlanGenerating;
        TokenUsage = TokenUsage.None;
        StartedAt = now;

        AddDomainEvent(new AgentRunStartedDomainEvent(Id, GroupId, MessageId, AuthorId, ParticipantIds));
        AddDomainEvent(new PlanGenerationRequestedDomainEvent(Id, configuration.AgentOwnerId));
    }

    // only a group starts runs, it has checked the author and the agent
    internal static AgentRun Start(GroupId groupId, GroupMessageId messageId, Member author, AgentConfigurationSnapshot configuration,
        GroupSnapshot group, DateTime now)
    {
        return new AgentRun(groupId, messageId, author, configuration, group, now);
    }

    // a run that left plan generation was cancelled or handled by an earlier notification
    public bool IsGeneratingPlan()
    {
        return Status == AgentRunStatus.PlanGenerating;
    }

    // the calls the model left after its last round, each checked again against the calls before it; the answer template is
    // kept only when every reference points to a step with a result
    public void CreatePlan(IReadOnlyList<ToolCall> calls, TokenUsage usage, DateTime now, string? answerTemplate = null)
    {
        CheckRule(new AgentRunMustBeInStatusRule(Status, "create the plan", AgentRunStatus.PlanGenerating));
        CheckRule(new ExecutionPlanMustHaveCallsRule(calls));
        CheckRule(new ExecutionPlanMustNotBeTooLongRule(calls));

        // the same rules the model got answers from, the run does not trust infrastructure
        var tools = Group.GetTools();
        for (var i = 0; i < calls.Count; i++)
            CheckRule(new ToolCallMustFollowRulesRule(tools, calls[i], calls.Take(i).ToList()));

        Plan = ExecutionPlan.Create(calls, answerTemplate, tools);
        Status = AgentRunStatus.AwaitingApproval;
        TokenUsage = TokenUsage.Add(usage);
        PlanCreatedAt = now;

        AddDomainEvent(new ExecutionPlanCreatedDomainEvent(Id, GroupId, AuthorId, ParticipantIds, Plan.Id));
    }

    // the model needed no tools, the text becomes a message of the group and is not kept here
    public void Answer(string text, TokenUsage usage, DateTime now)
    {
        CheckRule(new AgentRunMustBeInStatusRule(Status, "answer the prompt", AgentRunStatus.PlanGenerating));

        TokenUsage = TokenUsage.Add(usage);
        Complete(text.Length <= MaxAnswerLength ? text : text[..MaxAnswerLength] + CutAnswer, now);
    }

    // a failure is a state, not an exception, so the queue does not call the model again
    public void FailPlanGeneration(string reason, TokenUsage? usage, DateTime now)
    {
        CheckRule(new AgentRunMustBeInStatusRule(Status, "fail the plan generation", AgentRunStatus.PlanGenerating));

        Status = AgentRunStatus.PlanGenerationFailed;
        FailureReason = reason;
        TokenUsage = TokenUsage.Add(usage ?? TokenUsage.None);
        EndedAt = now;

        AddDomainEvent(new PlanGenerationFailedDomainEvent(Id, GroupId, AuthorId, ParticipantIds, reason));
    }

    // the run ended while the model was still answering; nobody uses the answer, but the owner of the key pays for it
    public void RecordUsage(TokenUsage usage)
    {
        TokenUsage = TokenUsage.Add(usage);
    }

    public void ApprovePlan(MemberId deciderId, DateTime now)
    {
        CheckRule(new OnlyAuthorCanDecideAboutPlanRule(AuthorId, deciderId));
        CheckRule(new AgentRunMustBeInStatusRule(Status, "approve the plan", AgentRunStatus.AwaitingApproval));

        Status = AgentRunStatus.Executing;
        DecidedAt = now;

        AddDomainEvent(new ExecutionPlanApprovedDomainEvent(Id, GroupId, AuthorId, ParticipantIds));
        // a plan has at least one step, so there is a first one
        AddDomainEvent(new PlanStepReadyDomainEvent(Id, Plan!.NextStep!.ToolCallId));
    }

    public void RejectPlan(MemberId deciderId, DateTime now)
    {
        CheckRule(new OnlyAuthorCanDecideAboutPlanRule(AuthorId, deciderId));
        CheckRule(new AgentRunMustBeInStatusRule(Status, "reject the plan", AgentRunStatus.AwaitingApproval));

        CancelPendingSteps();

        Status = AgentRunStatus.Rejected;
        DecidedAt = now;
        EndedAt = now;

        AddDomainEvent(new AgentRunRejectedDomainEvent(Id, GroupId, AuthorId, ParticipantIds));
    }

    // a step the run can request now, a repeated or late command finds false and does nothing
    public bool CanRequestStep(MemberToolCallId toolCallId)
    {
        return Status == AgentRunStatus.Executing && Plan?.NextStep?.ToolCallId == toolCallId && Plan.StepInProgress is null;
    }

    // results are the ones of the completed calls of this run; the handler saves the returned call together with the run, null
    // when a value filled from results does not fit and the run stopped without a call
    public MemberToolCall? RequestStep(MemberToolCallId toolCallId, IReadOnlyDictionary<MemberToolCallId, string> results, DateTime now)
    {
        CheckRule(new AgentRunMustBeInStatusRule(Status, "request a step", AgentRunStatus.Executing));

        var step = FindStep(toolCallId);
        var executor = Group.GetExecutor(step.Call.ToolId);
        var tool = executor.Tools.Single(t => t.ToolId == step.Call.ToolId);

        var arguments = Plan!.Request(step, tool, results, out var problem);
        StepChanged(step);

        if (arguments is null)
        {
            Fail(step, PlanStepStatus.Failed.ToString(), problem, now);
            return null;
        }

        return MemberToolCall.Request(step.ToolCallId, GroupId, executor.MemberId, Id,
            new CalledTool(tool.ToolId.InstallationId, tool.ToolId.MethodKey, tool.Returns), arguments, now);
    }

    // the call of the step ended; also after a cancel, then only the step changes
    public void EndStep(MemberToolCallId toolCallId, MemberToolCallStatus status, string? reason, DateTime now)
    {
        var step = FindStep(toolCallId);

        // a repeated command finds the step already ended
        if (!step.IsInProgress)
            return;

        step.End(status);
        StepChanged(step);

        if (Status != AgentRunStatus.Executing)
            return;

        // the first failure stops the plan, later steps may depend on its side effects
        if (step.Status != PlanStepStatus.Completed)
            Fail(step, status.ToString(), reason, now);
        else if (Plan!.NextStep is { } next)
            AddDomainEvent(new PlanStepReadyDomainEvent(Id, next.ToolCallId));
        else
            Complete(answer: null, now);
    }

    // the author or the owner of the group stops the run at any moment before its end; the others learn that it was the owner
    public void Cancel(MemberId requesterId, MemberId groupOwnerId, DateTime now)
    {
        CheckRule(new OnlyAuthorOrGroupOwnerCanCancelRunRule(AuthorId, groupOwnerId, requesterId));
        CheckRule(new AgentRunMustBeInStatusRule(Status, "cancel the run", AgentRunStatus.PlanGenerating, AgentRunStatus.AwaitingApproval,
            AgentRunStatus.Executing));

        Stop(requesterId == AuthorId ? null : StoppedByGroupOwner, now);
    }

    // the server stops the run, for example with its group; a run that already ended stays as it is
    public void Abort(string reason, DateTime now)
    {
        if (EndedAt is null)
            Stop(reason, now);
    }

    // the run may not work for a member that is gone or on its device: it stops without its author, who alone decides about the
    // plan, and without the executor of a step that has not ended; a member whose steps all ended is not needed any more. The
    // members are the ones of the group that are not revoked, a deleted group has none (null)
    public void AbortWithoutMembers(IReadOnlyCollection<MemberId>? memberIds, DateTime now)
    {
        if (memberIds is null)
        {
            Abort(GroupWasDeleted, now);
            return;
        }

        if (!memberIds.Contains(AuthorId))
        {
            Abort($"the author {AuthorName} no longer takes part in the group", now);
            return;
        }

        foreach (var step in Plan?.GetUnfinishedSteps() ?? [])
        {
            var executor = Group.GetExecutor(step.Call.ToolId);
            if (memberIds.Contains(executor.MemberId))
                continue;

            Abort($"step {step.Number} ({step.Call.ToolId.MethodKey}) cannot run: {executor.Name} no longer takes part in the group", now);
            return;
        }
    }

    private PlanStep FindStep(MemberToolCallId toolCallId)
    {
        var step = Plan?.Steps.FirstOrDefault(s => s.ToolCallId == toolCallId);
        CheckRule(new PlanStepMustExistRule(step, toolCallId));
        return step!;
    }

    private void Complete(string? answer, DateTime now)
    {
        Status = AgentRunStatus.Completed;
        EndedAt = now;

        AddDomainEvent(new AgentRunCompletedDomainEvent(Id, GroupId, AuthorId, ParticipantIds, answer));
    }

    private void Fail(PlanStep step, string outcome, string? reason, DateTime now)
    {
        CancelPendingSteps();

        Status = AgentRunStatus.Failed;
        FailureReason = $"step {step.Number} ({step.Call.ToolId.MethodKey}) {outcome}: {reason ?? "no reason given"}";
        EndedAt = now;

        AddDomainEvent(new AgentRunFailedDomainEvent(Id, GroupId, AuthorId, ParticipantIds, FailureReason));
    }

    // the step in progress ends with its call, which the event tells to cancel
    private void Stop(string? reason, DateTime now)
    {
        CancelPendingSteps();

        Status = AgentRunStatus.Cancelled;
        FailureReason = reason;
        EndedAt = now;

        AddDomainEvent(new AgentRunCancelledDomainEvent(Id, GroupId, AuthorId, ParticipantIds, reason, Plan?.StepInProgress?.ToolCallId));
    }

    private void CancelPendingSteps()
    {
        foreach (var step in Plan?.CancelPending() ?? [])
            StepChanged(step);
    }

    private void StepChanged(PlanStep step)
    {
        AddDomainEvent(new PlanStepChangedDomainEvent(Id, GroupId, AuthorId, ParticipantIds, step.ToolCallId, step.Number, step.Status));
    }
}
