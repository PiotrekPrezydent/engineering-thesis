using System.Text.Json;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// one tool of the run as the model sees it; the generator never runs it, a call of the model only becomes a call of the plan
internal sealed class PlanningToolFunction : AIFunctionDeclaration
{
    public const string ResultPrefix = "{{result:";
    public const string ErrorPrefix = "Error: ";

    private readonly RunTool _tool;

    public PlanningToolFunction(RunTool tool, MemberSnapshot executor, string alias)
    {
        _tool = tool;
        Name = alias;
        Description = string.IsNullOrWhiteSpace(tool.Description)
            ? $"{tool.ToolId.MethodKey} (device: {executor.Name})"
            : $"{tool.Description} (device: {executor.Name})";
        JsonSchema = ToolJsonSchema.Build(tool);
        ReturnJsonSchema = ToolJsonSchema.BuildReturns(tool);
    }

    public override string Name { get; }
    public override string Description { get; }
    public override JsonElement JsonSchema { get; }
    public override JsonElement? ReturnJsonSchema { get; }

    public bool HasParameters => _tool.Parameters.Count > 0;

    public static string ResultOf(int number)
    {
        return $"{ResultPrefix}{number}}}}}";
    }

    // the arguments as the model gave them, with "{{result:N}}" references found; the rules judge the call
    public ToolCall ToCall(IDictionary<string, object?>? arguments)
    {
        return new ToolCall(
            _tool.ToolId,
            (arguments ?? new Dictionary<string, object?>())
                .Select(a => new ToolCallArgument(a.Key, ArgumentSourceParser.Parse(ToJson(a.Value))))
                .ToList());
    }

    // provider adapters give json elements, anything else is written the way microsoft.extensions.ai writes it
    private static string ToJson(object? value)
    {
        return value is JsonElement element ? element.GetRawText() : JsonSerializer.Serialize(value, AIJsonUtilities.DefaultOptions);
    }
}
