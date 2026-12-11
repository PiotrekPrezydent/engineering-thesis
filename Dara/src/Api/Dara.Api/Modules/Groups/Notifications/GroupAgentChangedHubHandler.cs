using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Api.Modules.Groups.Notifications;

// the members read the agent of the group again
public sealed class GroupAgentChangedHubHandler : HubEventHandler<GroupAgentChangedIntegrationEvent>
{
    public GroupAgentChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(GroupAgentChangedIntegrationEvent e)
    {
        var notification = new GroupAgentChangedNotification(e.GroupId);

        yield return new HubNotification(nameof(GroupAgentChangedNotification), HubGroups.Clients(e.MemberIds),
            client => client.OnGroupAgentChanged(notification));
    }
}
