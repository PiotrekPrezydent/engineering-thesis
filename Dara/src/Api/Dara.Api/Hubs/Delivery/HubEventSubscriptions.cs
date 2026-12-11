using Dara.Api.Modules.Authorization.Notifications;
using Dara.Api.Modules.Identity.Notifications;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;

namespace Dara.Api.Hubs.Delivery;

// every hub handler of Modules/*/Notifications/ in one place, subscribed while the host is built, so before the
// outbox workers of the modules start; leaving one handler out is one line
public static class HubEventSubscriptions
{
    public static void Subscribe(IEventBus eventBus, HubDeliveryQueue queue)
    {
        eventBus.Subscribe(new ClientRegisteredHubHandler(queue));
        eventBus.Subscribe(new ClientRenamedHubHandler(queue));
        eventBus.Subscribe(new ClientRevokedHubHandler(queue));
        eventBus.Subscribe(new RelationsChangedHubHandler(queue));
    }
}
