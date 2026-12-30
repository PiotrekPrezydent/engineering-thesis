using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Plugins.Integration.PluginInstallations;

namespace Dara.Api.Modules.Plugins.Notifications;

// the device reads its manifest, downloads the files it lacks and confirms them
public sealed class ClientPluginsChangedHubHandler : HubEventHandler<ClientPluginsChangedIntegrationEvent>
{
    public ClientPluginsChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ClientPluginsChangedIntegrationEvent e)
    {
        var notification = new ClientPluginsChangedNotification(e.ClientId);

        yield return new HubNotification(nameof(ClientPluginsChangedNotification), [HubGroups.Client(e.ClientId)],
            client => client.OnClientPluginsChanged(notification));
    }
}
