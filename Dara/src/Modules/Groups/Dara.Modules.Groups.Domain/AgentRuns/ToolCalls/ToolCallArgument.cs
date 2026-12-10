namespace Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

public record ToolCallArgument(string Name, ArgumentSource Source) : IValueObject;
