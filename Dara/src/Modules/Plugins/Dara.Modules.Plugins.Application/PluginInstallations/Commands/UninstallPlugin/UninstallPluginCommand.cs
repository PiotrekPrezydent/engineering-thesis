using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.UninstallPlugin;

public record UninstallPluginCommand(Guid InstallationId, Guid ClientId) : ICommand;
