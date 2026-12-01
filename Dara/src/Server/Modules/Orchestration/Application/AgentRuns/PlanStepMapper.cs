using System.Text.Json;
using System.Text.Json.Nodes;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Dara.Server.Modules.Orchestration.Integration;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns;

// a step by ids shown with the names the run saw and the arguments as the model wrote them, no domain type leaves
internal static class PlanStepMapper
{
    public static PlanStepSnapshot ToSnapshot(AgentRun agentRun, PlanStep step)
    {
        var tool = ToolOf(agentRun, step);
        return new PlanStepSnapshot(step.Id.Value, step.Number, tool.ParticipantId.Value, tool.ParticipantName, tool.ToolId.Value,
            tool.Name, ArgumentsJson(step.Call));
    }

    public static RunTool ToolOf(AgentRun agentRun, PlanStep step)
    {
        return agentRun.Tools.Single(t => t.ToolId == step.Call.ToolId);
    }

    // one json object, a result reference stays as the text the model wrote
    public static string ArgumentsJson(ToolCall call)
    {
        var arguments = new JsonObject();
        foreach (var argument in call.Arguments)
            arguments[argument.Name] = ToNode(argument.Source);

        return arguments.ToJsonString();
    }

    // the concrete values that went to the client, null before the step was sent
    public static string? SentArgumentsJson(PlanStep step)
    {
        if (step.SentArguments is null)
            return null;

        var arguments = new JsonObject();
        foreach (var argument in step.SentArguments)
            arguments[argument.Name] = JsonNode.Parse(argument.Json);

        return arguments.ToJsonString();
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
