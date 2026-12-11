using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Api.Modules.Identity.Notifications;

// every client of the account learns about the revoke, then the revoked client goes into the registry and its hub
// connections are closed; both in HubDeliveryWorker, not in the thread of the outbox worker of the module
public sealed class ClientRevokedHubHandler : HubEventHandler<ClientRevokedIntegrationEvent>
{
    public ClientRevokedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ClientRevokedIntegrationEvent integrationEvent)
    {
        var notification = new ClientRevokedNotification(integrationEvent.ClientId);

        yield return new HubNotification(nameof(ClientRevokedNotification), [HubGroups.User(integrationEvent.UserId)],
            client => client.OnClientRevoked(notification));
        yield return new HubDisconnect(integrationEvent.ClientId);
    }
}
