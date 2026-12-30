using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Api.Modules.Groups.Notifications;

// the members that stay and the removed one (MemberIds is the state after the change)
public sealed class MemberRemovedFromGroupHubHandler : HubEventHandler<MemberRemovedFromGroupIntegrationEvent>
{
    public MemberRemovedFromGroupHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(MemberRemovedFromGroupIntegrationEvent e)
    {
        var notification = new GroupMembersChangedNotification(e.GroupId, e.MemberId, GroupMemberChanges.Removed);

        yield return new HubNotification(nameof(GroupMembersChangedNotification), HubGroups.Clients(e.MemberIds.Append(e.MemberId).Distinct()),
            client => client.OnGroupMembersChanged(notification));
    }
}
