using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.UninstallPlugin;

public record UninstallPluginCommand(Guid ClientId, Guid PluginId) : ICommand;
