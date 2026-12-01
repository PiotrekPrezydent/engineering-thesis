using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

public record ToolCallArgument(string Name, ArgumentSource Source) : IValueObject;
