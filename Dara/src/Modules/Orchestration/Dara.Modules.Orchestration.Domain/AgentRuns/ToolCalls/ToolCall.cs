using Dara.BuildingBlocks.Domain;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

// one call the model asked for, the tool by id, arguments by parameter name
public record ToolCall(ToolId ToolId, IReadOnlyList<ToolCallArgument> Arguments) : IValueObject;
