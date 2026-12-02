using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.RemovePlugin;

public record RemovePluginCommand(Guid PluginId) : ICommand;
