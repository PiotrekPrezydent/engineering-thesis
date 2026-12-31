using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Authorization.Integration.RelationTuples;
using Dara.Modules.Identity.Application.AccessControl;

namespace Dara.Api.Modules.Authorization.Notifications;

// the account that got or lost a relation through the api reads its lists again; no other subject can be granted one
public sealed class RelationsChangedHubHandler : HubEventHandler<RelationsChangedIntegrationEvent>
{
    public RelationsChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(RelationsChangedIntegrationEvent integrationEvent)
    {
        if (integrationEvent.SubjectType != IdentityAuth.User.Value || integrationEvent.SubjectRelation is not null)
            yield break;

        var notification = new AccessChangedNotification(integrationEvent.ObjectType, integrationEvent.ObjectId);

        yield return new HubNotification(nameof(AccessChangedNotification), [HubGroups.User(integrationEvent.SubjectId)],
            client => client.OnAccessChanged(notification));
    }
}
