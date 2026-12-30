using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.RemoveInstallation;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Events.PluginInstallationCreated;

// the plugin may be removed or the client revoked while the installation is being saved; their cleanup does not see it
// then, so the new installation looks at both after its own save
internal class RemoveInstallationWithoutParentsNotificationHandler : IDomainEventNotificationHandler<PluginInstallationCreatedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IPluginRepository _plugins;
    private readonly IPluginSubscriberRepository _subscribers;

    public RemoveInstallationWithoutParentsNotificationHandler(IInternalCommandScheduler commandScheduler, IPluginRepository plugins, IPluginSubscriberRepository subscribers)
    {
        _commandScheduler = commandScheduler;
        _plugins = plugins;
        _subscribers = subscribers;
    }

    public async Task HandleAsync(PluginInstallationCreatedNotification notification)
    {
        var installation = notification.DomainEvent;
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);
        var subscriber = await _subscribers.FindByIdAsync(installation.SubscriberId);
        if (plugin.IsRemoved || subscriber is null or { IsRevoked: true })
        {
            await _commandScheduler.EnqueueAsync(new RemoveInstallationCommand(installation.SubscriberId.Value, installation.InstallationId.Value));
        }
    }
}
