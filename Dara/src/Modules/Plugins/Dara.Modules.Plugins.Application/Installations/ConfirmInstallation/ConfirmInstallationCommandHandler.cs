using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Installations.ConfirmInstallation;

public class ConfirmInstallationCommandHandler : ICommandHandler<ConfirmInstallationCommand>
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
        var installationId = new PluginInstallationId(command.InstallationId);
        var installation = await _installations.GetByIdAsync(installationId);

        // an installation of another client looks like a missing one
        if (installation.ClientId != new ClientId(command.ClientId))
        {
            throw new EntityNotFoundException("PluginInstallation", installationId);
        }

        var plugin = await _plugins.GetByIdAsync(installation.PluginId);
        installation.ConfirmInstalled(plugin, new PluginReleaseId(command.ReleaseId), command.Hash);
    }
}
