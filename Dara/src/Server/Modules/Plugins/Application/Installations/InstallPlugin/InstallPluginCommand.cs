using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.InstallPlugin;

// returns the id of the new installation
public record InstallPluginCommand(Guid ClientId, Guid PluginId) : ICommand<Guid>;
