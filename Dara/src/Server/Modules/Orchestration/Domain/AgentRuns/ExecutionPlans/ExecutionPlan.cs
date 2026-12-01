using System.Text.Encodings.Web;
using System.Text.Json;
using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Dara.Server.Modules.Orchestration.Domain.Types;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

// steps of one plan run one by one in the order of the model, the first failure stops the rest
public class ExecutionPlan : Entity
{
    // a filled text keeps its letters, it is data for the client and the author, not html
    private static readonly JsonSerializerOptions TextOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public ExecutionPlanId Id { get; private set; }

    public IReadOnlyList<PlanStep> Steps => _steps.AsReadOnly();
    private List<PlanStep> _steps;

    // the first step not sent yet, null when there is none
    public PlanStep? NextStep => _steps.Where(s => s.Status == PlanStepStatus.Pending).MinBy(s => s.Number);

    // at most one step is sent or running at a time
    public PlanStep? StepInProgress => _steps.FirstOrDefault(s => s.IsInProgress);

    internal bool HasFailedStep => _steps.Any(s => s.Status is PlanStepStatus.Failed or PlanStepStatus.TimedOut);

#pragma warning disable CS8618
    private ExecutionPlan()
    {
    }
#pragma warning restore CS8618

    private ExecutionPlan(List<PlanStep> steps)
    {
        Id = new ExecutionPlanId(Guid.NewGuid());
        _steps = steps;
    }

    // call i becomes step i, so result references need no rewriting
    internal static ExecutionPlan Create(IReadOnlyList<ToolCall> calls)
    {
        return new ExecutionPlan(calls.Select((call, i) => PlanStep.Create(i + 1, call)).ToList());
    }

    public PlanStep FindStep(PlanStepId stepId)
    {
        var step = _steps.FirstOrDefault(s => s.Id == stepId);
        CheckRule(new PlanStepMustExistRule(step, stepId));
        return step!;
    }

    // the values of the arguments, or null when a value filled from results does not fit; the step failed then
    internal IReadOnlyList<ResolvedArgument>? Send(PlanStep step, RunTool tool)
    {
        // one step at a time, so every result it refers to is already there
        CheckRule(new PlanMustHaveNoStepInProgressRule(StepInProgress));
        CheckRule(new PlanStepMustBeNextRule(NextStep, step));

        var arguments = step.Call.Arguments.Select(a => new ResolvedArgument(a.Name, Resolve(a.Source))).ToList();

        // literals were checked with the plan, texts filled from results are checked only now
        var problems = arguments
            .SelectMany(a => ParameterType(tool, a.Name)?.Validate(a.Json).Select(p => ToolCallRules.WithName(a.Name, p)) ?? [])
            .ToList();

        if (problems.Count > 0)
        {
            step.Fail($"values filled from results do not fit: {string.Join("; ", problems)}");
            return null;
        }

        step.MarkSent(arguments);
        return arguments;
    }

    // false when nothing changed: the step already runs or its result came before the ack
    internal bool Acknowledge(PlanStep step)
    {
        CheckRule(new PlanStepMustBeSentRule(step));
        if (step.Status != PlanStepStatus.Sent)
            return false;

        step.MarkRunning();
        return true;
    }

    internal void Complete(PlanStep step, string resultJson, TypeDescription? returns)
    {
        CheckRule(new PlanStepMustBeWaitingForResultRule(step));

        // a client cannot return a value its function type does not allow
        if (returns?.Validate(resultJson) is { Count: > 0 } problems)
        {
            step.Fail($"the result does not fit the return type: {string.Join("; ", problems.Select(p => ToolCallRules.WithName("result", p)))}");
            return;
        }

        step.Complete(resultJson);
    }

    internal void Fail(PlanStep step, string reason)
    {
        CheckRule(new PlanStepMustBeWaitingForResultRule(step));
        step.Fail(reason);
    }

    // false when the step already ended, a disconnect after the result changes nothing
    internal bool TimeOut(PlanStep step)
    {
        if (!step.IsInProgress)
            return false;

        step.TimeOut();
        return true;
    }

    // after a failure or a cancel, steps not sent yet will never run
    internal IReadOnlyList<PlanStep> CancelPending()
    {
        var pending = _steps.Where(s => s.Status == PlanStepStatus.Pending).ToList();
        foreach (var step in pending)
            step.Cancel();

        return pending;
    }

    private static TypeDescription? ParameterType(RunTool tool, string name)
    {
        return tool.Parameters.FirstOrDefault(p => p.Name == name)?.Type;
    }

    private string Resolve(ArgumentSource source)
    {
        return source switch
        {
            LiteralSource literal => literal.Json,
            CallResultSource result => ResultOf(result.CallNumber),
            // text results go in without quotes, other results as json text
            TemplateSource template => JsonSerializer.Serialize(ResultTemplate.Fill(template.Text, ResultOf), TextOptions),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "unknown argument source")
        };
    }

    // steps run in order, so a step a sent step refers to has completed
    private string ResultOf(int number)
    {
        return _steps.Single(s => s.Number == number).ResultJson ?? "null";
    }
}
