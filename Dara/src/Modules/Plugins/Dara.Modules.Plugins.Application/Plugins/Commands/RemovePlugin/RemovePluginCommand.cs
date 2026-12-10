using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;

public record RemovePluginCommand(Guid PluginId) : ICommand;
