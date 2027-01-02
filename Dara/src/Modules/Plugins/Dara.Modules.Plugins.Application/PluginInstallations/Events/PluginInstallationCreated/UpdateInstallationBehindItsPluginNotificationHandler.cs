using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.UpdateInstallationDocumentation;
using Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.UpdateInstallationTarget;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Events.PluginInstallationCreated;

// the author may publish while the installation is being saved; the handlers of the new release and of the new documentation
// do not see it then, so the new installation compares itself with the plugin after its own save
internal class UpdateInstallationBehindItsPluginNotificationHandler : IDomainEventNotificationHandler<PluginInstallationCreatedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IPluginRepository _plugins;
    private readonly IPluginInstallationRepository _installations;

    public UpdateInstallationBehindItsPluginNotificationHandler(IInternalCommandScheduler commandScheduler, IPluginRepository plugins,
        IPluginInstallationRepository installations)
    {
        _commandScheduler = commandScheduler;
        _plugins = plugins;
        _installations = installations;
    }

    public async Task HandleAsync(PluginInstallationCreatedNotification notification)
    {
        // uninstalled in the meantime
        var installation = await _installations.FindByIdAsync(notification.DomainEvent.InstallationId);
        if (installation is null)
        {
            return;
        }

        var plugin = await _plugins.GetByIdAsync(installation.PluginId);
        var clientId = installation.SubscriberId.Value;
        if (installation.TargetReleaseId != plugin.CurrentReleaseId)
        {
            await _commandScheduler.EnqueueAsync(new UpdateInstallationTargetCommand(clientId, installation.Id.Value, plugin.CurrentReleaseId.Value));
        }
        else if (installation.TargetDocumentationId != plugin.CurrentDocumentationId)
        {
            await _commandScheduler.EnqueueAsync(new UpdateInstallationDocumentationCommand(clientId, installation.Id.Value));
        }
    }
}
