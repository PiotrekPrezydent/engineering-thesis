using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Api.Modules.Groups.Notifications;

// the members read the name and the owner of the group again
public sealed class GroupDetailsChangedHubHandler : HubEventHandler<GroupDetailsChangedIntegrationEvent>
{
    public GroupDetailsChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(GroupDetailsChangedIntegrationEvent e)
    {
        var notification = new GroupDetailsChangedNotification(e.GroupId);

        yield return new HubNotification(nameof(GroupDetailsChangedNotification), HubGroups.Clients(e.MemberIds),
            client => client.OnGroupDetailsChanged(notification));
    }
}
