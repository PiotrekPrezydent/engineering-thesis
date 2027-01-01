using System.Globalization;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

// rules of one call against the tools of the run and the calls accepted before it, empty when valid;
// every problem at once, so the model can fix the whole call in one round
public static class ToolCallRules
{
    public static IReadOnlyList<string> Check(IReadOnlyList<RunTool> tools, ToolCall call, IReadOnlyList<ToolCall> earlier)
    {
        var tool = tools.FirstOrDefault(t => t.ToolId == call.ToolId);
        if (tool is null)
            return [$"tool {call.ToolId.MethodKey} of installation {call.ToolId.InstallationId.Value} is not part of this run"];

        var problems = new List<string>();

        foreach (var name in call.Arguments.GroupBy(a => a.Name).Where(g => g.Count() > 1).Select(g => g.Key))
            problems.Add($"{name} is given more than once");

        foreach (var argument in call.Arguments.DistinctBy(a => a.Name))
        {
            var parameter = tool.Parameters.FirstOrDefault(p => p.Name == argument.Name);
            if (parameter is null)
            {
                problems.Add($"{argument.Name} is not a parameter of {tool.ToolId.MethodKey}, it takes {ParameterNames(tool)}");
                continue;
            }

            problems.AddRange(CheckSource(parameter, argument.Source, tools, earlier));
        }

        foreach (var missing in tool.Parameters.Where(p => p.IsRequired && call.Arguments.All(a => a.Name != p.Name)))
            problems.Add($"{missing.Name} is required");

        return problems;
    }

    private static IEnumerable<string> CheckSource(ToolParameter parameter, ArgumentSource source, IReadOnlyList<RunTool> tools,
        IReadOnlyList<ToolCall> earlier)
    {
        // a result can come only from a call accepted earlier
        foreach (var number in source.CallNumbers.Where(n => !IsEarlier(n, earlier)))
        {
            yield return earlier.Count == 0
                ? $"{parameter.Name} uses result {number}, but there are no earlier results"
                : $"{parameter.Name} uses result {number}, but only results 1-{earlier.Count} exist";
        }

        switch (source)
        {
            case LiteralSource literal when literal.Json.Length > ResultTemplate.MaxFilledLength:
                yield return $"{parameter.Name} must have at most {ResultTemplate.MaxFilledLength} characters";
                break;

            case LiteralSource literal when ResultTemplate.ContainsReference(literal.Json):
                yield return $"{parameter.Name}: {{{{result:N}}}} can be a whole argument or a part of a text argument, "
                             + "not a part of an object or an array";
                break;

            case LiteralSource literal:
                foreach (var problem in parameter.Type.Validate(literal.Json))
                    yield return WithName(parameter.Name, problem);
                break;

            // a call without a result cannot be used, and its type must fit the parameter
            case CallResultSource result when ToolOf(result.CallNumber, tools, earlier) is { } tool:
                var type = tool.Returns;
                if (type is null)
                    yield return $"{parameter.Name} cannot take the result of call {result.CallNumber}, it returns nothing";
                else if (!parameter.Type.Accepts(type))
                    yield return $"{parameter.Name} cannot take the result of call {result.CallNumber}: "
                                 + $"it returns {Describe(type)}, the parameter needs {Describe(parameter.Type)}";
                break;

            // the filled text is checked against the parameter when the step is requested
            case TemplateSource template:
                if (parameter.Type is not StringType)
                    yield return $"{parameter.Name} is not text, it cannot hold a text with results; give the whole value as {{{{result:N}}}}";

                foreach (var number in template.Numbers.Where(n => ToolOf(n, tools, earlier) is { Returns: null }))
                    yield return $"{parameter.Name} uses result {number}, but call {number} returns nothing";
                break;
        }
    }

    private static bool IsEarlier(int number, IReadOnlyList<ToolCall> earlier)
    {
        return number >= 1 && number <= earlier.Count;
    }

    // null also for a call of a tool the run does not have: that call has its own error, and nothing is known about its result
    private static RunTool? ToolOf(int number, IReadOnlyList<RunTool> tools, IReadOnlyList<ToolCall> earlier)
    {
        return IsEarlier(number, earlier) ? tools.FirstOrDefault(t => t.ToolId == earlier[number - 1].ToolId) : null;
    }

    // "count must be at most 10", "address.zip: must be a string", "paths[0]: must be a string"
    internal static string WithName(string name, string problem)
    {
        if (problem.StartsWith('['))
            return name + problem;

        var colon = problem.IndexOf(": ", StringComparison.Ordinal);
        return colon > 0 && !problem[..colon].Contains(' ') ? $"{name}.{problem}" : $"{name} {problem}";
    }

    private static string Describe(TypeDescriptor type)
    {
        var name = type switch
        {
            StringType s => DescribeText(s),
            IntegerType i => "an integer" + Range(i.Minimum, i.Maximum),
            NumberType n => "a number" + Range(n.Minimum, n.Maximum),
            BooleanType => "a boolean",
            ArrayType array => $"an array, each item {Describe(array.Items)}",
            ObjectType => "an object",
            _ => "a value"
        };

        return type.IsNullable ? $"{name} or null" : name;
    }

    // constraints tell the model why one text does not fit another
    private static string DescribeText(StringType type)
    {
        if (type.Enum is not null)
            return $"one of: {string.Join(", ", type.Enum)}";

        var parts = new List<string>();
        if (type.Format is not null)
            parts.Add($"in format {type.Format}");
        if (type.Pattern is not null)
            parts.Add($"matching {type.Pattern}");
        if (type.MinLength is > 0)
            parts.Add($"of at least {type.MinLength} characters");
        if (type.MaxLength is not null)
            parts.Add($"of at most {type.MaxLength} characters");

        return parts.Count == 0 ? "a string" : $"a string {string.Join(", ", parts)}";
    }

    // bounds tell the model why one integer does not fit another
    private static string Range(decimal? minimum, decimal? maximum)
    {
        return (minimum, maximum) switch
        {
            ({ } min, { } max) => string.Create(CultureInfo.InvariantCulture, $" from {min} to {max}"),
            ({ } min, null) => string.Create(CultureInfo.InvariantCulture, $" of at least {min}"),
            (null, { } max) => string.Create(CultureInfo.InvariantCulture, $" of at most {max}"),
            _ => ""
        };
    }

    private static string ParameterNames(RunTool tool)
    {
        return tool.Parameters.Count == 0 ? "no arguments" : string.Join(", ", tool.Parameters.Select(p => p.Name));
    }
}
