namespace Dara.Server.Modules.Plugins.Integration;

// the function id is the id of the installed function
public record ToolDto(Guid FunctionId, string Name, string Description, IReadOnlyList<ToolParameterDto> Parameters, TypeDto? Returns);
