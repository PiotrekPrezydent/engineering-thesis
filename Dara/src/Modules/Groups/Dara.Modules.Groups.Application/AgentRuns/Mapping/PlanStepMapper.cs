using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.Mapping;

// a step shown with the member and the tool the run froze and the arguments as the model wrote them, no domain type leaves
internal static class PlanStepMapper
{
    // the author reads the arguments before the approval, so letters stay letters instead of \u codes
    private static readonly JsonSerializerOptions TextOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // an installation belongs to one client, so the tool of a step has one executor in the snapshot
    public static (MemberSnapshot Executor, RunTool Tool) ToolOf(AgentRun agentRun, PlanStep step)
    {
        var executor = agentRun.Group.GetExecutor(step.Call.ToolId);
        return (executor, executor.Tools.Single(t => t.ToolId == step.Call.ToolId));
    }

    // one json object, a result reference stays as the text {{result:N}}
    public static string ArgumentsJson(ToolCall call)
    {
        var arguments = new JsonObject();
        foreach (var argument in call.Arguments)
            arguments[argument.Name] = ToNode(argument.Source);

        return arguments.ToJsonString(TextOptions);
    }

    // the concrete values a tool call got, one json object
    public static string ResolvedArgumentsJson(IReadOnlyList<ResolvedArgument> resolved)
    {
        var arguments = new JsonObject();
        foreach (var argument in resolved)
            arguments[argument.Name] = ParseOrText(argument.Json);

        return arguments.ToJsonString(TextOptions);
    }

    private static JsonNode? ToNode(ArgumentSource source)
    {
        return source switch
        {
            LiteralSource literal => ParseOrText(literal.Json),
            CallResultSource result => JsonValue.Create($"{{{{result:{result.CallNumber}}}}}"),
            TemplateSource template => JsonValue.Create(template.Text),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "unknown argument source")
        };
    }

    // the rules accept only valid json, a text keeps the plan readable anyway
    private static JsonNode? ParseOrText(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return JsonValue.Create(json);
        }
    }
}
