using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

// one call the model asked for, the tool by id, arguments by parameter name
public record ToolCall(ToolId ToolId, IReadOnlyList<ToolCallArgument> Arguments) : IValueObject;
