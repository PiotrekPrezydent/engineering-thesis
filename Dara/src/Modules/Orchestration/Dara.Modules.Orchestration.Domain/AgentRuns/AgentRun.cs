using Dara.BuildingBlocks.Domain;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Orchestration.Domain.AgentRuns.Rules;
using Dara.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Groups.Rules;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns;

// one prompt to a plan the author approves, then its steps one by one, on the frozen settings and tools of its start
public class AgentRun : Entity, IAggregateRoot
{
    public AgentRunId Id { get; private set; }

    public GroupId GroupId { get; private set; }
    public ParticipantId AuthorId { get; private set; }
    public string AuthorName { get; private set; }
    public Guid MessageId { get; private set; }
    public string Prompt { get; private set; }

    public AgentRunStatus Status { get; private set; }
    public string? FailureReason { get; private set; }

    public DateTime StartedAt { get; private set; }
    public DateTime? PlanCreatedAt { get; private set; }
    public DateTime? DecidedAt { get; private set; }
    public DateTime? EndedAt { get; private set; }

    // flattened from the snapshots, the run does not depend on live aggregates
    public RunSettings Settings { get; private set; }
    public IReadOnlyList<RunTool> Tools { get; private set; }

    // null until the model made a plan
    public ExecutionPlan? Plan { get; private set; }

    // concurrency token, every change of the run raises it, so two commands cannot both change one run
    public int Version { get; private set; }

#pragma warning disable CS8618
    private AgentRun()
    {
    }
#pragma warning restore CS8618

    private AgentRun(GroupSnapshot group, string authorName, IReadOnlyList<RunTool> tools, ParticipantId authorId,
        Guid messageId, string prompt)
    {
        Id = new AgentRunId(Guid.NewGuid());
        GroupId = group.GroupId;
        AuthorId = authorId;
        AuthorName = authorName;
        MessageId = messageId;
        Prompt = prompt;

        Status = AgentRunStatus.PlanGenerating;
        StartedAt = DateTime.UtcNow;

        Settings = new RunSettings(group.Name, group.ChatClientProviderName, group.ClientModelName, group.Endpoint);
        Tools = tools;
        Version = 1;

        AddDomainEvent(new AgentRunStartedDomainEvent(Id, GroupId, AuthorId, MessageId));
        AddDomainEvent(new PlanGenerationRequestedDomainEvent(Id));
    }

    // the snapshots are built by the application: revoked clients and clients offline are already left out
    public static AgentRun Start(
        GroupSnapshot group,
        IReadOnlyList<ParticipantSnapshot> participants,
        IReadOnlyList<ParticipantToolSnapshot> tools,
        ParticipantId authorId,
        Guid messageId,
        string prompt)
    {
        CheckStartRule(new AuthorMustBeGroupParticipantRule(group, authorId));
        CheckStartRule(new AuthorMustBeActiveParticipantRule(participants, authorId));
        CheckStartRule(new PromptMustBeProvidedRule(prompt));

        // only members of the group can get steps of the plan
        var members = participants
            .Where(p => group.ParticipantIds.Contains(p.ParticipantId))
            .ToDictionary(p => p.ParticipantId, p => p.Name);

        var runTools = tools
            .Where(t => members.ContainsKey(t.ParticipantId))
            .Select(t => RunTool.From(t, members[t.ParticipantId]))
            .ToList();

        CheckStartRule(new RunMustHaveToolsRule(runTools));

        return new AgentRun(group, members[authorId], runTools, authorId, messageId, prompt);
    }

    // a run that left plan generation was handled by an earlier notification
    public bool IsGeneratingPlan()
    {
        return Status == AgentRunStatus.PlanGenerating;
    }

    // the calls the model left after its last round, each checked again against the calls before it
    public void CreatePlan(IReadOnlyList<ToolCall> calls)
    {
        CheckRule(new AgentRunMustBeInStatusRule(Status, AgentRunStatus.PlanGenerating, "create the plan"));
        CheckRule(new ExecutionPlanMustHaveCallsRule(calls));

        // the same rules the model got answers from, the run does not trust infrastructure
        for (var i = 0; i < calls.Count; i++)
            CheckRule(new ToolCallMustFollowRulesRule(Tools, calls[i], calls.Take(i).ToList()));

        Plan = ExecutionPlan.Create(calls);
        Status = AgentRunStatus.AwaitingApproval;
        PlanCreatedAt = DateTime.UtcNow;
        Version++;

        AddDomainEvent(new ExecutionPlanCreatedDomainEvent(Id, GroupId, AuthorId, Plan.Id,
            Plan.Steps.Select(step => new PlannedStep(step.Id, step.Call.ToolId)).ToList()));
    }

    // a failure is a state, not an exception, so the outbox loop does not call the model again
    public void FailPlanGeneration(string reason)
    {
        CheckRule(new AgentRunMustBeInStatusRule(Status, AgentRunStatus.PlanGenerating, "fail the plan generation"));

        Status = AgentRunStatus.PlanGenerationFailed;
        FailureReason = reason;
        EndedAt = DateTime.UtcNow;
        Version++;

        AddDomainEvent(new PlanGenerationFailedDomainEvent(Id, GroupId, AuthorId, reason));
    }

    public void ApprovePlan(ParticipantId deciderId)
    {
        CheckRule(new OnlyAuthorCanDecideAboutPlanRule(AuthorId, deciderId));
        CheckRule(new AgentRunMustBeInStatusRule(Status, AgentRunStatus.AwaitingApproval, "approve the plan"));

        Status = AgentRunStatus.Executing;
        DecidedAt = DateTime.UtcNow;
        Version++;

        AddDomainEvent(new ExecutionPlanApprovedDomainEvent(Id, GroupId, AuthorId));

        // a plan has at least one step, so there is a first one
        AddDomainEvent(new PlanStepReadyDomainEvent(Id, Plan!.NextStep!.Id));
    }

    public void RejectPlan(ParticipantId deciderId)
    {
        CheckRule(new OnlyAuthorCanDecideAboutPlanRule(AuthorId, deciderId));
        CheckRule(new AgentRunMustBeInStatusRule(Status, AgentRunStatus.AwaitingApproval, "reject the plan"));

        Status = AgentRunStatus.Rejected;
        DecidedAt = DateTime.UtcNow;
        EndedAt = DecidedAt;
        Version++;

        AddDomainEvent(new AgentRunRejectedDomainEvent(Id, GroupId, AuthorId));
    }

    public PlanStep FindStep(PlanStepId stepId)
    {
        CheckRule(new PlanStepMustExistRule(Plan?.Steps.FirstOrDefault(s => s.Id == stepId), stepId));
        return Plan!.FindStep(stepId);
    }

    // a step the run can send now, a repeated or late send command finds false and does nothing
    public bool CanSendStep(PlanStepId stepId)
    {
        return Status == AgentRunStatus.Executing && Plan?.NextStep?.Id == stepId && Plan.StepInProgress is null;
    }

    // resolves the arguments and marks the step as sent; saved before the client gets it, so a fast result finds it
    public StepDispatch? SendStep(PlanStepId stepId)
    {
        CheckRule(new AgentRunMustBeInStatusRule(Status, AgentRunStatus.Executing, "send a step"));

        var step = FindStep(stepId);
        var tool = ToolOf(step);
        var arguments = Plan!.Send(step, tool);
        Version++;
        StepChanged(step);

        // a value filled from results did not fit, the step failed and the run stops
        if (arguments is null)
        {
            Continue();
            return null;
        }

        var dispatch = new StepDispatch(Id, step.Id, tool.ParticipantId, tool.ToolId, tool.Name, arguments);
        AddDomainEvent(new PlanStepSentDomainEvent(dispatch));
        return dispatch;
    }

    // the client took the step and runs the function; also after a cancel, the step still runs on the client
    public void AcknowledgeStep(PlanStepId stepId, ParticipantId clientId)
    {
        var step = FindStep(stepId);
        CheckRule(new ResultMustComeFromStepParticipantRule(ToolOf(step).ParticipantId, clientId));

        if (!Plan!.Acknowledge(step))
            return;

        Version++;
        StepChanged(step);
    }

    // also after a cancel, a late result of the step already sent is recorded
    public void CompleteStep(PlanStepId stepId, ParticipantId clientId, string? resultJson)
    {
        var step = FindStep(stepId);
        var tool = ToolOf(step);
        CheckRule(new ResultMustComeFromStepParticipantRule(tool.ParticipantId, clientId));

        // a function without a result answers with nothing
        Plan!.Complete(step, resultJson ?? "null", tool.Returns);
        Version++;
        StepChanged(step);
        Continue();
    }

    // an error on the client, or a step it rejected because the function is not available now
    public void FailStep(PlanStepId stepId, ParticipantId clientId, string reason)
    {
        var step = FindStep(stepId);
        CheckRule(new ResultMustComeFromStepParticipantRule(ToolOf(step).ParticipantId, clientId));

        Plan!.Fail(step, reason);
        Version++;
        StepChanged(step);
        Continue();
    }

    // no ack in time, or the client of the step in progress disconnected; a step already ended stays as it is
    public void TimeOutStep(PlanStepId stepId)
    {
        var step = FindStep(stepId);
        if (!Plan!.TimeOut(step))
            return;

        Version++;
        StepChanged(step);
        Continue();
    }

    // the step in progress of a client that disconnected, if this run has one
    public PlanStep? FindStepInProgressOf(ParticipantId clientId)
    {
        var step = Plan?.StepInProgress;
        return step is not null && ToolOf(step).ParticipantId == clientId ? step : null;
    }

    // the author stops the run, steps not sent yet will never run
    public void Cancel(ParticipantId deciderId)
    {
        CheckRule(new OnlyAuthorCanDecideAboutPlanRule(AuthorId, deciderId));
        CheckRule(new AgentRunMustBeInStatusRule(Status, AgentRunStatus.Executing, "cancel the run"));

        foreach (var step in Plan!.CancelPending())
            StepChanged(step);

        Status = AgentRunStatus.Cancelled;
        EndedAt = DateTime.UtcNow;
        Version++;

        AddDomainEvent(new AgentRunCancelledDomainEvent(Id, GroupId, AuthorId));
    }

    // after a step ended: the next step, or the end of the run
    private void Continue()
    {
        if (Status != AgentRunStatus.Executing)
            return;

        // the first failure stops the plan, later steps may depend on its side effects
        var failed = Plan!.Steps.FirstOrDefault(s => s.Status is PlanStepStatus.Failed or PlanStepStatus.TimedOut);
        if (failed is not null)
        {
            foreach (var step in Plan.CancelPending())
                StepChanged(step);

            Status = AgentRunStatus.Failed;
            FailureReason = $"step {failed.Number} ({ToolOf(failed).Name}) {failed.Status}: {failed.FailureReason}";
            EndedAt = DateTime.UtcNow;
            AddDomainEvent(new AgentRunFailedDomainEvent(Id, GroupId, AuthorId, FailureReason));
            return;
        }

        var next = Plan.NextStep;
        if (next is null)
        {
            Status = AgentRunStatus.Completed;
            EndedAt = DateTime.UtcNow;
            AddDomainEvent(new AgentRunCompletedDomainEvent(Id, GroupId, AuthorId));
            return;
        }

        AddDomainEvent(new PlanStepReadyDomainEvent(Id, next.Id));
    }

    private RunTool ToolOf(PlanStep step)
    {
        return Tools.Single(t => t.ToolId == step.Call.ToolId);
    }

    private void StepChanged(PlanStep step)
    {
        AddDomainEvent(new PlanStepChangedDomainEvent(Id, GroupId, AuthorId, step.Id, step.Number, step.Status));
    }

    // a static factory has no entity to check its rules on
    private static void CheckStartRule(IBuisnessRule rule)
    {
        if (rule.IsBroken())
            throw new BuisnessRuleValidationException(rule);
    }
}
