using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.UninstallPlugin;

internal class UninstallPluginCommandHandler : ICommandHandler<UninstallPluginCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public UninstallPluginCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(UninstallPluginCommand command)
    {
        var installation = await _installations.GetOwnedAsync(command.InstallationId, command.ClientId);

        installation.Remove();
        _installations.Remove(installation);
    }
}
