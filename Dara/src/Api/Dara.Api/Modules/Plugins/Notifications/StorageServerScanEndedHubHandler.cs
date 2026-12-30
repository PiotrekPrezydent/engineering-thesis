using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Plugins.Integration.FileStorageServers;

namespace Dara.Api.Modules.Plugins.Notifications;

// only the owner may see the result of a scan
public sealed class StorageServerScanEndedHubHandler : HubEventHandler<StorageServerScanEndedIntegrationEvent>
{
    public StorageServerScanEndedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(StorageServerScanEndedIntegrationEvent e)
    {
        var notification = new StorageServerScanEndedNotification(e.ServerId);

        yield return new HubNotification(nameof(StorageServerScanEndedNotification), [HubGroups.User(e.OwnerId)],
            client => client.OnStorageServerScanEnded(notification));
    }
}
