using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Authorization.Integration.RelationTuples;
using Dara.Modules.Identity.Application.AccessControl;

namespace Dara.Api.Modules.Authorization.Notifications;

// the subject of a relation granted or revoked through the api reads its lists again: an account (user) or one client
// (client); a set of subjects (group#member) or another type gets no signal
public sealed class RelationsChangedHubHandler : HubEventHandler<RelationsChangedIntegrationEvent>
{
    public RelationsChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(RelationsChangedIntegrationEvent integrationEvent)
    {
        if (integrationEvent.SubjectRelation is not null)
            yield break;

        string group;
        if (integrationEvent.SubjectType == IdentityAuth.User.Value)
            group = HubGroups.User(integrationEvent.SubjectId);
        else if (integrationEvent.SubjectType == IdentityAuth.Client.Value)
            group = HubGroups.Client(integrationEvent.SubjectId);
        else
            yield break;

        var notification = new AccessChangedNotification(integrationEvent.ObjectType, integrationEvent.ObjectId);

        yield return new HubNotification(nameof(AccessChangedNotification), [group], client => client.OnAccessChanged(notification));
    }
}
