using System.Text.Json;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Microsoft.Extensions.AI;

namespace Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns.Generation;

// one tool of the run as the model sees it; a call is checked by the domain rules and recorded instead of running,
// and the model gets {{result:N}} or the problems to fix
internal sealed class PlanningToolFunction : AIFunction
{
    public const string ResultPrefix = "{{result:";
    public const string ErrorPrefix = "Error: ";

    private readonly RunTool _tool;
    private readonly IReadOnlyList<RunTool> _tools;

    // shared by all tools of one generation, the order is the numbering
    private readonly List<ToolCall> _calls;

    public PlanningToolFunction(RunTool tool, string alias, IReadOnlyList<RunTool> tools, List<ToolCall> calls)
    {
        _tool = tool;
        _tools = tools;
        _calls = calls;
        Name = alias;
        Description = string.IsNullOrWhiteSpace(tool.Description)
            ? $"{tool.Name} (device: {tool.ParticipantName})"
            : $"{tool.Description} (device: {tool.ParticipantName})";
        JsonSchema = ToolJsonSchema.Build(tool);
        ReturnJsonSchema = ToolJsonSchema.BuildReturns(tool);
    }

    public override string Name { get; }
    public override string Description { get; }
    public override JsonElement JsonSchema { get; }
    public override JsonElement? ReturnJsonSchema { get; }

    // an error goes back as text, an exception would end the loop after three rounds; a rejected call uses no number
    protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var call = new ToolCall(
            _tool.ToolId,
            arguments.Select(a => new ToolCallArgument(a.Key, ArgumentSourceParser.Parse(ToJson(a.Value)))).ToList());

        var problems = ToolCallRules.Check(_tools, call, _calls);
        if (problems.Count > 0)
            return ValueTask.FromResult<object?>(ErrorPrefix + string.Join("; ", problems));

        _calls.Add(call);
        return ValueTask.FromResult<object?>($"{ResultPrefix}{_calls.Count}}}}}");
    }

    // provider adapters give json elements, anything else is written the way the loop writes it
    private static string ToJson(object? value)
    {
        return value is JsonElement element ? element.GetRawText() : JsonSerializer.Serialize(value, AIJsonUtilities.DefaultOptions);
    }
}
