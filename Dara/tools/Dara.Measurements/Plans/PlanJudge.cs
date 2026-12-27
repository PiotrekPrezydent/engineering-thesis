using System.Text.Json;

namespace Dara.Measurements.Plans;

// a step of a plan as steps_json keeps it
public sealed record PlannedStep(int Number, string Device, string Method, JsonElement Arguments);

// compares a plan with the answer key. The order of steps does not matter, a wrong order of dependent steps shows as a
// wrong reference
public sealed class PlanJudge(IReadOnlyDictionary<(string Device, string Method, string Parameter), string?> defaults)
{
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
            || reason == "the server did not get a plan in time";
    }

    public string Judge(PromptKey prompt, IReadOnlyList<PlannedStep> plan)
    {
        // a text where steps were needed
        if (plan.Count == 0 && prompt.Steps.Count > 0)
            return PlanClass.NoPlan;

        // which step of the plan stands for which step of the key, in the order of the key, so a reference finds its source
        var numbers = new Dictionary<int, int>();
        var matches = new List<(StepKey Key, PlannedStep Step)>();
        var left = plan.ToList();
        var missing = new List<StepKey>();
        for (var i = 0; i < prompt.Steps.Count; i++)
        {
            var key = prompt.Steps[i];
            var candidates = left.Where(s => s.Device == key.Device && key.Methods.Contains(s.Method)).ToList();
            if (candidates.Count == 0)
            {
                missing.Add(key);
                continue;
            }

            var step = candidates.FirstOrDefault(s => HasCorrectArguments(key, s)) ?? candidates[0];
            left.Remove(step);
            numbers[i + 1] = step.Number;
            matches.Add((key, step));
        }

        // the right function on another device: instead of a missing step, or next to correct ones on a device the prompt left out
        if (left.Any(s => missing.Any(k => k.Methods.Contains(s.Method))
                || prompt.Steps.Any(k => k.Methods.Contains(s.Method)) && !prompt.Steps.Any(k => k.Methods.Contains(s.Method) && k.Device == s.Device)))
            return PlanClass.WrongDevice;
        if (missing.Count > 0 && left.Count > 0)
            return PlanClass.WrongFunction;
        if (missing.Count > 0 || left.Count > 0)
            return PlanClass.StepCount;

        return matches.All(m => HasCorrectArguments(m.Key, m.Step)) ? PlanClass.Correct : PlanClass.WrongArgument;

        bool HasCorrectArguments(StepKey key, PlannedStep step)
        {
            var given = step.Arguments.EnumerateObject().ToDictionary(a => a.Name, a => a.Value, StringComparer.Ordinal);
            foreach (var (name, expected) in key.Arguments)
                if (!expected.Accepts(given.TryGetValue(name, out var value) ? value : null, n => numbers.TryGetValue(n, out var number) ? number : null))
                    return false;

            return given.Where(a => !key.Arguments.ContainsKey(a.Key)).All(a => IsDefault(step, a.Key, a.Value));
        }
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
}
