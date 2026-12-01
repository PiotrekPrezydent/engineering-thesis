namespace Dara.Server.Modules.Plugins.Integration;

// default is the json value the client uses when the model leaves the parameter out
public record ToolParameterDto(string Name, string Description, TypeDto Type, bool IsRequired, string? DefaultJson);
