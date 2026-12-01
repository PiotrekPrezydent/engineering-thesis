using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.UninstallPlugin;

public record UninstallPluginCommand(Guid ClientId, Guid PluginId) : ICommand;
