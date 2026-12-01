using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemovePluginFromClient;

// runs in the outbox loop after the save: one queued command per client that has the plugin
public class PluginRemovedFromCollectionNotificationHandler : IDomainEventNotificationHandler<PluginRemovedFromCollectionNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IClientPluginRegistryRepository _registries;

    public PluginRemovedFromCollectionNotificationHandler(IInternalCommandScheduler commandScheduler, IClientPluginRegistryRepository registries)
    {
        _commandScheduler = commandScheduler;
        _registries = registries;
    }

    public async Task HandleAsync(PluginRemovedFromCollectionNotification notification)
    {
        var pluginId = notification.DomainEvent.PluginId;
        foreach (var registry in await _registries.GetWithPluginAsync(pluginId))
        {
            await _commandScheduler.EnqueueAsync(new RemovePluginFromClientCommand(registry.Id.Value, pluginId.Value));
        }
    }
}
