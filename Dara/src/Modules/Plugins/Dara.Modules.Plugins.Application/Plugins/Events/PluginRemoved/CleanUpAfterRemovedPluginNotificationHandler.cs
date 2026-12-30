using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.RemoveInstallation;
using Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeletePluginFiles;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginRemoved;

// runs in the outbox loop after the save: one queued command per installation of the plugin and one for its files
internal class CleanUpAfterRemovedPluginNotificationHandler : IDomainEventNotificationHandler<PluginRemovedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IPluginInstallationRepository _installations;

    public CleanUpAfterRemovedPluginNotificationHandler(IInternalCommandScheduler commandScheduler, IPluginInstallationRepository installations)
    {
        _commandScheduler = commandScheduler;
        _installations = installations;
    }

    public async Task HandleAsync(PluginRemovedNotification notification)
    {
        foreach (var installation in await _installations.GetByPluginAsync(notification.DomainEvent.PluginId))
        {
            await _commandScheduler.EnqueueAsync(new RemoveInstallationCommand(installation.SubscriberId.Value, installation.Id.Value));
        }

        await _commandScheduler.EnqueueAsync(new DeletePluginFilesCommand(notification.DomainEvent.PluginId.Value));
    }
}
