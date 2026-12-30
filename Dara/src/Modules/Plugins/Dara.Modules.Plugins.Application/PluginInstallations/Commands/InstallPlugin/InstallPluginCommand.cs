using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.InstallPlugin;

// returns the id of the new installation
public record InstallPluginCommand(Guid ClientId, Guid PluginId) : ICommand<Guid>;
