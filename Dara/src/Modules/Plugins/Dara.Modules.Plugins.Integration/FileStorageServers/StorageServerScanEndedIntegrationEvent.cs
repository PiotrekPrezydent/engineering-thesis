using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Plugins.Integration.FileStorageServers;

// a scan ended or failed; the api tells the owner of the server by signalr, the result is read over http
public record StorageServerScanEndedIntegrationEvent : IntegrationEventBase
{
    public Guid ServerId { get; init; }
    public Guid OwnerId { get; init; }

    public StorageServerScanEndedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid serverId, Guid ownerId) : base(eventId, occurredOn)
    {
        ServerId = serverId;
        OwnerId = ownerId;
    }
}
