using Dara.Modules.Groups.Domain.Members.Tools;

namespace Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

// one call the model asked for, the tool by id, arguments by parameter name
public record ToolCall(ToolId ToolId, IReadOnlyList<ToolCallArgument> Arguments) : IValueObject;
