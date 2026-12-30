using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Api.Modules.Identity.Notifications;

// every client of the account learns about a new one
public sealed class ClientRegisteredHubHandler : HubEventHandler<ClientRegisteredIntegrationEvent>
{
    public ClientRegisteredHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ClientRegisteredIntegrationEvent integrationEvent)
    {
        var notification = new ClientRegisteredNotification(integrationEvent.ClientId, integrationEvent.Kind, integrationEvent.Name);

        yield return new HubNotification(nameof(ClientRegisteredNotification), [HubGroups.User(integrationEvent.UserId)],
            client => client.OnClientRegistered(notification));
    }
}
