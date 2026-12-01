using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemoveCollectionFromClient;

// runs in the outbox loop after the save: one queued command per client of the account
public class CollectionUnsubscribedNotificationHandler : IDomainEventNotificationHandler<CollectionUnsubscribedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IClientPluginRegistryRepository _registries;

    public CollectionUnsubscribedNotificationHandler(IInternalCommandScheduler commandScheduler, IClientPluginRegistryRepository registries)
    {
        _commandScheduler = commandScheduler;
        _registries = registries;
    }

    public async Task HandleAsync(CollectionUnsubscribedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        foreach (var registry in await _registries.GetByOwnerAsync(domainEvent.UserId))
        {
            await _commandScheduler.EnqueueAsync(new RemoveCollectionFromClientCommand(registry.Id.Value, domainEvent.CollectionId.Value));
        }
    }
}
