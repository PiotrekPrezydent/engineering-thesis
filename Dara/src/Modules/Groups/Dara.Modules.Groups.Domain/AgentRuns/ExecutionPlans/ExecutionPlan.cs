using System.Text.Encodings.Web;
using System.Text.Json;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;

// steps of one plan run one by one in the order of the model, the first failure stops the rest
public class ExecutionPlan : Entity
{
    // a filled text keeps its letters, it is data for the client and the author, not html
    private static readonly JsonSerializerOptions TextOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public ExecutionPlanId Id { get; private set; }

    public IReadOnlyList<PlanStep> Steps => _steps.AsReadOnly();

    private List<PlanStep> _steps;

    // the first step not requested yet, null when there is none
    public PlanStep? NextStep => _steps.Where(s => s.Status == PlanStepStatus.Pending).MinBy(s => s.Number);

    // at most one step waits for its call at a time
    public PlanStep? StepInProgress => _steps.FirstOrDefault(s => s.IsInProgress);

    // ef core fills the properties
#pragma warning disable CS8618
    private ExecutionPlan() { }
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

    // the values of the arguments, or null with the problem when a value filled from results does not fit; the step failed then
    internal IReadOnlyList<ResolvedArgument>? Request(PlanStep step, RunTool tool, IReadOnlyDictionary<MemberToolCallId, string> results,
        out string? problem)
    {
        // one step at a time, so every result it refers to is already there
        CheckRule(new PlanMustHaveNoStepInProgressRule(StepInProgress));
        CheckRule(new PlanStepMustBeNextRule(NextStep, step));

        var arguments = step.Call.Arguments.Select(a => new ResolvedArgument(a.Name, Resolve(a.Source, results))).ToList();

        // literals were checked with the plan, texts filled from results are checked only now
        var problems = arguments
            .SelectMany(a => ParameterType(tool, a.Name)?.Validate(a.Json).Select(p => ToolCallRules.WithName(a.Name, p)) ?? [])
            .ToList();
        if (problems.Count > 0)
        {
            step.Fail();
            problem = $"values filled from results do not fit: {string.Join("; ", problems)}";
            return null;
        }

        step.MarkRequested();
        problem = null;
        return arguments;
    }

    // after a failure or a cancel, steps not requested yet will never run
    internal IReadOnlyList<PlanStep> CancelPending()
    {
        var pending = _steps.Where(s => s.Status == PlanStepStatus.Pending).OrderBy(s => s.Number).ToList();

        foreach (var step in pending)
            step.Cancel();

        return pending;
    }

    private static TypeDescriptor? ParameterType(RunTool tool, string name)
    {
        return tool.Parameters.FirstOrDefault(p => p.Name == name)?.Type;
    }

    private string Resolve(ArgumentSource source, IReadOnlyDictionary<MemberToolCallId, string> results)
    {
        return source switch
        {
            LiteralSource literal => literal.Json,
            CallResultSource result => ResultOf(result.CallNumber),
            // text results go in without quotes, other results as json text
            TemplateSource template => JsonSerializer.Serialize(ResultTemplate.Fill(template.Text, ResultOf), TextOptions),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "unknown argument source")
        };

        // steps run in order, so the call of an earlier step has completed
        string ResultOf(int number) => results[_steps.Single(s => s.Number == number).ToolCallId];
    }
}
