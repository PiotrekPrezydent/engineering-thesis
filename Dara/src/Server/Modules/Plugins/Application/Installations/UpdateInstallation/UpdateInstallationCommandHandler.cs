using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.UpdateInstallation;

public class UpdateInstallationCommandHandler : ICommandHandler<UpdateInstallationCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;

    public UpdateInstallationCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins)
    {
        _installations = installations;
        _plugins = plugins;
    }

    public async Task HandleAsync(UpdateInstallationCommand command)
    {
        var installation = await _installations.GetByIdAsync(new PluginInstallationId(command.InstallationId));
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);
        installation.UpdateToRelease(plugin, new PluginReleaseId(command.ReleaseId));
    }
}
