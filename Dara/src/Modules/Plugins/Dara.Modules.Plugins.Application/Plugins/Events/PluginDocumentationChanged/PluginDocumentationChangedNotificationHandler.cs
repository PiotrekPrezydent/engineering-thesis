using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Application.Installations.InternalCommands.RepublishInstallation;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginDocumentationChanged;

// runs in the outbox loop after the save: every installation of the plugin publishes its state again
public class PluginDocumentationChangedNotificationHandler : IDomainEventNotificationHandler<PluginDocumentationChangedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IPluginInstallationRepository _installations;

    public PluginDocumentationChangedNotificationHandler(IInternalCommandScheduler commandScheduler, IPluginInstallationRepository installations)
    {
        _commandScheduler = commandScheduler;
        _installations = installations;
    }

    public async Task HandleAsync(PluginDocumentationChangedNotification notification)
    {
        foreach (var installation in await _installations.GetByPluginAsync(notification.DomainEvent.PluginId))
        {
            await _commandScheduler.EnqueueAsync(new RepublishInstallationCommand(installation.SubscriberId.Value, installation.Id.Value));
        }
    }
}
