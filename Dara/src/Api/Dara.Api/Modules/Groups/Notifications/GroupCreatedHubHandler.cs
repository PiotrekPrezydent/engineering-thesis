using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Api.Modules.Groups.Notifications;

// the owner sees its new group on every device of the client
public sealed class GroupCreatedHubHandler : HubEventHandler<GroupCreatedIntegrationEvent>
{
    public GroupCreatedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(GroupCreatedIntegrationEvent e)
    {
        var notification = new GroupCreatedNotification(e.GroupId, e.Name);

        yield return new HubNotification(nameof(GroupCreatedNotification), [HubGroups.Client(e.OwnerId)],
            client => client.OnGroupCreated(notification));
    }
}
