using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Api.Modules.Groups.Notifications;

// every former member drops the group
public sealed class GroupDeletedHubHandler : HubEventHandler<GroupDeletedIntegrationEvent>
{
    public GroupDeletedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(GroupDeletedIntegrationEvent e)
    {
        var notification = new GroupDeletedNotification(e.GroupId);

        yield return new HubNotification(nameof(GroupDeletedNotification), HubGroups.Clients(e.MemberIds),
            client => client.OnGroupDeleted(notification));
    }
}
