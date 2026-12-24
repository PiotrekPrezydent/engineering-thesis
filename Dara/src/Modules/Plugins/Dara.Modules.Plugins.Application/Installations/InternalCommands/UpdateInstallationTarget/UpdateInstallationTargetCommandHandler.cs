using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.Installations.InternalCommands.UpdateInstallationTarget;

public class UpdateInstallationTargetCommandHandler : ICommandHandler<UpdateInstallationTargetCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;
    private readonly IPluginSubscriberRepository _subscribers;

    public UpdateInstallationTargetCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins, IPluginSubscriberRepository subscribers)
    {
        _installations = installations;
        _plugins = plugins;
        _subscribers = subscribers;
    }

    public async Task HandleAsync(UpdateInstallationTargetCommand command)
    {
        // uninstalled in the meantime
        var installation = await _installations.FindByIdAsync(new PluginInstallationId(command.InstallationId));
        if (installation is null)
        {
            return;
        }

        var releaseId = new PluginReleaseId(command.ReleaseId);
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);

        // a newer release has its own command, this one could come after it and move the target back
        if (plugin.IsRemoved || plugin.CurrentReleaseId != releaseId || installation.TargetReleaseId == releaseId)
        {
            return;
        }

        // another account gets a release only with its consent
        var subscriber = await _subscribers.FindByIdAsync(installation.SubscriberId);
        if (subscriber?.UserId != plugin.OwnerId)
        {
            return;
        }

        installation.ChangeTarget(plugin, releaseId, plugin.CurrentDocumentationId);
    }
}
