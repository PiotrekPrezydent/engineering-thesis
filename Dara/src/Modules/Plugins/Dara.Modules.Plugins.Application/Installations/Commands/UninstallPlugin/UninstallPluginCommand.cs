using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.Commands.UninstallPlugin;

public record UninstallPluginCommand(Guid InstallationId, Guid ClientId) : ICommand;
