using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.Installations.InternalCommands.UpdateInstallationDocumentation;

public class UpdateInstallationDocumentationCommandHandler : ICommandHandler<UpdateInstallationDocumentationCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;
    private readonly IPluginSubscriberRepository _subscribers;

    public UpdateInstallationDocumentationCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins,
        IPluginSubscriberRepository subscribers)
    {
        _installations = installations;
        _plugins = plugins;
        _subscribers = subscribers;
    }

    public async Task HandleAsync(UpdateInstallationDocumentationCommand command)
    {
        // uninstalled in the meantime
        var installation = await _installations.FindByIdAsync(new PluginInstallationId(command.InstallationId));
        if (installation is null)
        {
            return;
        }

        var plugin = await _plugins.GetByIdAsync(installation.PluginId);

        // an installation on another release stays there: a new release has its own command, an older one was chosen by hand
        if (plugin.IsRemoved || installation.TargetReleaseId != plugin.CurrentReleaseId
            || installation.TargetDocumentationId == plugin.CurrentDocumentationId)
        {
            return;
        }

        // another account gets new descriptions only with its consent
        var subscriber = await _subscribers.FindByIdAsync(installation.SubscriberId);
        if (subscriber?.UserId != plugin.OwnerId)
        {
            return;
        }

        installation.ChangeTarget(plugin, plugin.CurrentReleaseId, plugin.CurrentDocumentationId);
    }
}
