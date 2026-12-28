using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Integration.FileStorageServers;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Events.StorageServerScanEnded;

public class PublishStorageServerScanEndedHandler : IDomainEventNotificationHandler<StorageServerScanEndedNotification>
{
    private readonly IFileStorageServerRepository _servers;
    private readonly IEventBus _eventBus;

    public PublishStorageServerScanEndedHandler(IFileStorageServerRepository servers, IEventBus eventBus)
    {
        _servers = servers;
        _eventBus = eventBus;
    }

    public async Task HandleAsync(StorageServerScanEndedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var server = await _servers.GetByIdAsync(domainEvent.StorageServerId);

        await _eventBus.PublishAsync(new StorageServerScanEndedIntegrationEvent(
            notification.EventIdOf<StorageServerScanEndedIntegrationEvent>(), domainEvent.OccurredOn, server.Id.Value, server.OwnerId.Value));
    }
}
