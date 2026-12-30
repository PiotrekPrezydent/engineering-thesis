using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.UpdateInstallationTarget;

internal class UpdateInstallationTargetCommandHandler : ICommandHandler<UpdateInstallationTargetCommand>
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

        var plugin = await _plugins.GetByIdAsync(installation.PluginId);
        var subscriber = await _subscribers.GetByIdAsync(installation.SubscriberId);
        installation.FollowRelease(plugin, subscriber, new PluginReleaseId(command.ReleaseId));
    }
}
