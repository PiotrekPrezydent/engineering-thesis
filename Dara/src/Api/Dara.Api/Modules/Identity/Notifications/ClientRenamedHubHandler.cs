using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Api.Modules.Identity.Notifications;

// every client of the account learns the new name
public sealed class ClientRenamedHubHandler : HubEventHandler<ClientRenamedIntegrationEvent>
{
    public ClientRenamedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ClientRenamedIntegrationEvent integrationEvent)
    {
        var notification = new ClientRenamedNotification(integrationEvent.ClientId, integrationEvent.Name);

        yield return new HubNotification(nameof(ClientRenamedNotification), [HubGroups.User(integrationEvent.UserId)],
            client => client.OnClientRenamed(notification));
    }
}
