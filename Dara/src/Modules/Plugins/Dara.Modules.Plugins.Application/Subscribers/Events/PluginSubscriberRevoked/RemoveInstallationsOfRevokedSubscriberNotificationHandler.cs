using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.RemoveInstallation;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.Subscribers.Events.PluginSubscriberRevoked;

// runs after the save, so it finds every installation saved before the revocation; one saved later removes itself
// (RemoveInstallationWithoutParentsNotificationHandler)
internal class RemoveInstallationsOfRevokedSubscriberNotificationHandler : IDomainEventNotificationHandler<PluginSubscriberRevokedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IPluginInstallationRepository _installations;

    public RemoveInstallationsOfRevokedSubscriberNotificationHandler(IInternalCommandScheduler commandScheduler, IPluginInstallationRepository installations)
    {
        _commandScheduler = commandScheduler;
        _installations = installations;
    }

    public async Task HandleAsync(PluginSubscriberRevokedNotification notification)
    {
        foreach (var installation in await _installations.GetBySubscriberAsync(notification.DomainEvent.SubscriberId))
        {
            await _commandScheduler.EnqueueAsync(new RemoveInstallationCommand(installation.SubscriberId.Value, installation.Id.Value));
        }
    }
}
