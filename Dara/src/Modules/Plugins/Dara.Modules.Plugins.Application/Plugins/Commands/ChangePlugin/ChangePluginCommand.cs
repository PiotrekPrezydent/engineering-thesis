using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.ChangePlugin;

// null leaves the field as it is, an empty description removes it
public record ChangePluginCommand(Guid PluginId, string? Name, string? Description) : ICommand;
