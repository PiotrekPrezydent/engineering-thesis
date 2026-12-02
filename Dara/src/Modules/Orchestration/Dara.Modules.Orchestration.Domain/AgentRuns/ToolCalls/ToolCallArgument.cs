using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

public record ToolCallArgument(string Name, ArgumentSource Source) : IValueObject;
