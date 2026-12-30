using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ConfirmInstallation;

internal class ConfirmInstallationCommandHandler : ICommandHandler<ConfirmInstallationCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;

    public ConfirmInstallationCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins)
    {
        _installations = installations;
        _plugins = plugins;
    }

    public async Task HandleAsync(ConfirmInstallationCommand command)
    {
        var installation = await _installations.GetOwnedAsync(command.InstallationId, command.ClientId);
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);

        installation.ConfirmInstalled(plugin, new PluginReleaseId(command.ReleaseId), command.Hash);
    }
}
