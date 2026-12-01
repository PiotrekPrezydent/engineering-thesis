using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Cascades.AutoUpdateInstallation;

public class AutoUpdateInstallationCommandHandler : ICommandHandler<AutoUpdateInstallationCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;

    public AutoUpdateInstallationCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins)
    {
        _installations = installations;
        _plugins = plugins;
    }

    public async Task HandleAsync(AutoUpdateInstallationCommand command)
    {
        var installation = await _installations.FindByIdAsync(new PluginInstallationId(command.InstallationId));
        if (installation is null)
        {
            return;
        }

        var releaseId = new PluginReleaseId(command.ReleaseId);
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);

        // auto update may have been turned off, or the target moved, in the meantime
        if (plugin.IsRemoved || !installation.AutoUpdate || plugin.FindRelease(releaseId) is null || installation.TargetReleaseId == releaseId)
        {
            return;
        }

        installation.UpdateToRelease(plugin, releaseId);
    }
}
