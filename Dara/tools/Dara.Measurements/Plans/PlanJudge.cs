using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dara.Measurements.Plans;

// a step of a plan as steps_json keeps it
public sealed record PlannedStep(int Number, string Device, string Method, JsonElement Arguments);

// compares a plan with the answer key. The order of steps does not matter, a wrong order of dependent steps shows as a
// wrong reference
public sealed partial class PlanJudge(AnswerKey key, IReadOnlyDictionary<(string Device, string Method, string Parameter), string?> defaults)
{
    private readonly Dictionary<string, Regex> _patterns = key.Patterns.ToDictionary(p => p.Key, p => new Regex(p.Value));

    // the class of a run without a plan, by the reason of the server; what is not named here is a fault of the model
    public static string ClassOfFailure(string reason)
    {
        if (reason is "the model provider failed" or "the model provider cannot be reached" or "the model provider refused the request because of its limits")
            return PlanClass.ProviderError;

        // the other limit of the server, of responses, ends with that word
        return reason.StartsWith("the model did not finish the plan within", StringComparison.Ordinal) && reason.EndsWith(" s", StringComparison.Ordinal)
            ? PlanClass.Timeout
            : PlanClass.NoPlan;
    }

    // not a result: a missing or refused key, a name nobody knows, tools that the server cannot describe or a server that
    // gave up on the run itself
    public static bool IsSetupError(string reason)
    {
        return reason.StartsWith("unknown model provider", StringComparison.Ordinal)
            || reason.Contains("api key", StringComparison.OrdinalIgnoreCase)
            || reason.Contains("has no model name", StringComparison.Ordinal)
            || reason.Contains("cannot be described to the model", StringComparison.Ordinal)
            || reason is "the server did not get a plan in time" or "the server failed to plan the run";
    }

    // sentOn: the date that the model got as today
    public Judgement Judge(PromptKey prompt, IReadOnlyList<PlannedStep> plan, DateOnly sentOn)
    {
        var classes = prompt.CorrectPlans.Select(steps => Compare(steps, plan, sentOn, byEffect: false)).ToList();
        return new Judgement(classes.Contains(PlanClass.Correct) ? PlanClass.Correct : classes[0],
            prompt.CorrectPlans.Any(steps => Compare(steps, plan, sentOn, byEffect: true) == PlanClass.Correct));
    }

    // byEffect: extra reads and the harmless arguments of the key do not count, and a result that is known beforehand may be
    // written as its number. A plan of reads only, where the author should
    // get an answer and no plan, stays wrong
    private string Compare(IReadOnlyList<StepKey> steps, IReadOnlyList<PlannedStep> plan, DateOnly sentOn, bool byEffect)
    {
        // a text where steps were needed
        if (plan.Count == 0 && steps.Count > 0)
            return PlanClass.NoPlan;

        // which step of the plan stands for which step of the key, in the order of the key, so a reference finds its source
        var numbers = new Dictionary<int, int>();
        var matches = new List<(StepKey Key, PlannedStep Step)>();
        var left = plan.ToList();
        var missing = new List<StepKey>();
        for (var i = 0; i < steps.Count; i++)
        {
            var expected = steps[i];
            var candidates = left.Where(s => s.Device == expected.Device && expected.Methods.Contains(s.Method)).ToList();
            if (candidates.Count == 0)
            {
                missing.Add(expected);
                continue;
            }

            var step = candidates.FirstOrDefault(s => HasCorrectArguments(expected, s)) ?? candidates[0];
            left.Remove(step);
            numbers[i + 1] = step.Number;
            matches.Add((expected, step));
        }

        if (byEffect && steps.Count > 0)
            left.RemoveAll(s => key.ReadOnly.Contains(s.Method));

        // the right function on another device: instead of a missing step, or next to correct ones on a device the prompt left out
        if (left.Any(s => missing.Any(k => k.Methods.Contains(s.Method))
                || steps.Any(k => k.Methods.Contains(s.Method)) && !steps.Any(k => k.Methods.Contains(s.Method) && k.Device == s.Device)))
            return PlanClass.WrongDevice;
        if (missing.Count > 0 && left.Count > 0)
            return PlanClass.WrongFunction;
        if (missing.Count > 0 || left.Count > 0)
            return PlanClass.StepCount;

        return matches.All(m => HasCorrectArguments(m.Key, m.Step)) ? PlanClass.Correct : PlanClass.WrongArgument;

        bool HasCorrectArguments(StepKey expected, PlannedStep step)
        {
            var given = step.Arguments.EnumerateObject().ToDictionary(a => a.Name, a => a.Value, StringComparer.Ordinal);
            if (given.Any(a => IsRefusedByFunction(step, a.Key, a.Value)))
                return false;

            foreach (var (name, argument) in expected.Arguments)
                if (!argument.Accepts(given.TryGetValue(name, out var value) ? value : null, sentOn, n => numbers.TryGetValue(n, out var number) ? number : null, byEffect))
                    return false;

            return given.Where(a => !expected.Arguments.ContainsKey(a.Key))
                .All(a => IsDefault(step, a.Key, a.Value) || byEffect && IsHarmless(step, a.Key, a.Value));
        }
    }

    // what a result will bring is not known yet, so it counts as one letter
    private bool IsRefusedByFunction(PlannedStep step, string parameter, JsonElement value)
    {
        return value.ValueKind == JsonValueKind.String
            && _patterns.TryGetValue($"{step.Method}.{parameter}", out var pattern)
            && !pattern.IsMatch(ResultPlace().Replace(value.GetString()!, "x"));
    }

    private bool IsHarmless(PlannedStep step, string parameter, JsonElement value)
    {
        var name = $"{step.Method}.{parameter}";
        return key.Harmless.Contains(name)
            || key.HarmlessValues.TryGetValue(name, out var allowed) && value.ValueKind == JsonValueKind.String
                && string.Equals(value.GetString()!.Trim(), allowed, StringComparison.OrdinalIgnoreCase);
    }

    private bool IsDefault(PlannedStep step, string parameter, JsonElement value)
    {
        if (!defaults.TryGetValue((step.Device, step.Method, parameter), out var json) || json is null)
            return value.ValueKind == JsonValueKind.Null;

        using var expected = JsonDocument.Parse(json);
        return expected.RootElement.ValueKind == JsonValueKind.String && value.ValueKind == JsonValueKind.String
            ? string.Equals(expected.RootElement.GetString()!.Trim(), value.GetString()!.Trim(), StringComparison.OrdinalIgnoreCase)
            : JsonElement.DeepEquals(expected.RootElement, value);
    }

    [GeneratedRegex(@"\{\{result:\d+\}\}")]
    private static partial Regex ResultPlace();
}
