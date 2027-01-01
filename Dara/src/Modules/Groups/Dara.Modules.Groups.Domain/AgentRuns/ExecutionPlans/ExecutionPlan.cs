using System.Text.Encodings.Web;
using System.Text.Json;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;

// steps of one plan run one by one in the order of the model, the first failure stops the rest; the answer template of the model
// becomes the answer of the run after the last step, filled with the results by the server
public class ExecutionPlan : Entity
{
    // the author reads every step before the decision
    public const int MaxSteps = 50;

    public const int MaxAnswerTemplateLength = 2000;

    // a filled text keeps its letters, it is data for the client and the author, not html
    private static readonly JsonSerializerOptions TextOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public ExecutionPlanId Id { get; private set; }

    public IReadOnlyList<PlanStep> Steps => _steps.AsReadOnly();

    private List<PlanStep> _steps;

    // the text of the model after the plan with {{result:N}} only for steps that return something, null when there was none
    public string? AnswerTemplate { get; private set; }

    // the first step not requested yet, null when there is none
    public PlanStep? NextStep => _steps.Where(s => s.Status == PlanStepStatus.Pending).MinBy(s => s.Number);

    // at most one step waits for its call at a time
    public PlanStep? StepInProgress => _steps.FirstOrDefault(s => s.IsInProgress);

    // the step in progress and the ones after it; a method, ef core would map a property as a second list of steps
    public IReadOnlyList<PlanStep> GetUnfinishedSteps() =>
        _steps.Where(s => s.Status is PlanStepStatus.Pending or PlanStepStatus.Requested).OrderBy(s => s.Number).ToList();

    // ef core fills the properties
#pragma warning disable CS8618
    private ExecutionPlan() { }
#pragma warning restore CS8618

    private ExecutionPlan(List<PlanStep> steps, string? answerTemplate)
    {
        Id = new ExecutionPlanId(Guid.NewGuid());
        _steps = steps;
        AnswerTemplate = answerTemplate;
    }

    // call i becomes step i, so result references need no rewriting; a template the server could not fill is dropped, the plan
    // stays valid without it
    internal static ExecutionPlan Create(IReadOnlyList<ToolCall> calls, string? answerTemplate, IReadOnlyList<RunTool> tools)
    {
        return new ExecutionPlan(calls.Select((call, i) => PlanStep.Create(i + 1, call)).ToList(), AcceptedTemplate(answerTemplate, calls, tools));
    }

    // the values of the arguments, or null with the problem when a value filled from results does not fit; the step failed then
    internal IReadOnlyList<ResolvedArgument>? Request(PlanStep step, RunTool tool, IReadOnlyDictionary<MemberToolCallId, string> results,
        out string? problem)
    {
        // one step at a time, so every result it refers to is already there
        CheckRule(new PlanMustHaveNoStepInProgressRule(StepInProgress));
        CheckRule(new PlanStepMustBeNextRule(NextStep, step));

        var values = step.Call.Arguments.Select(a => (a.Name, Json: Resolve(a.Source, results))).ToList();

        // literals were checked with the plan, texts filled from results are checked only now
        var problems = values.SelectMany(a => Problems(tool, a.Name, a.Json)).ToList();
        if (problems.Count > 0)
        {
            step.Fail();
            problem = $"values filled from results do not fit: {string.Join("; ", problems)}";
            return null;
        }

        step.MarkRequested();
        problem = null;
        return values.Select(a => new ResolvedArgument(a.Name, a.Json!)).ToList();
    }

    // after a rejection, a failure or a cancel, steps not requested yet will never run
    internal IReadOnlyList<PlanStep> CancelPending()
    {
        var pending = _steps.Where(s => s.Status == PlanStepStatus.Pending).OrderBy(s => s.Number).ToList();

        foreach (var step in pending)
            step.Cancel();

        return pending;
    }

    // every reference points to a call of the plan whose tool returns something
    private static string? AcceptedTemplate(string? template, IReadOnlyList<ToolCall> calls, IReadOnlyList<RunTool> tools)
    {
        var text = template?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxAnswerTemplateLength)
            return null;

        var returnsResult = ResultTemplate.FindReferences(text).All(n =>
            n >= 1 && n <= calls.Count && tools.FirstOrDefault(t => t.ToolId == calls[n - 1].ToolId)?.Returns is not null);
        return returnsResult ? text : null;
    }

    // null json: the text filled from results is too long
    private static IEnumerable<string> Problems(RunTool tool, string name, string? json)
    {
        if (json is null)
            return [$"{name} must have at most {ResultTemplate.MaxFilledLength} characters"];

        var type = tool.Parameters.FirstOrDefault(p => p.Name == name)?.Type;
        return type?.Validate(json).Select(p => ToolCallRules.WithName(name, p)) ?? [];
    }

    private string? Resolve(ArgumentSource source, IReadOnlyDictionary<MemberToolCallId, string> results)
    {
        return source switch
        {
            LiteralSource literal => literal.Json,
            CallResultSource result => ResultOf(result.CallNumber),
            // text results go in without quotes, other results as json text
            TemplateSource template => ResultTemplate.Fill(template.Text, ResultOf) is { } text ? JsonSerializer.Serialize(text, TextOptions) : null,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "unknown argument source")
        };

        // steps run in order, so the call of an earlier step has completed
        string ResultOf(int number) => results[_steps.Single(s => s.Number == number).ToolCallId];
    }
}
