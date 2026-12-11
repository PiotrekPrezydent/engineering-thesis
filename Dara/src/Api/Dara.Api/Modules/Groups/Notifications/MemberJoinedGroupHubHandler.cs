using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Api.Modules.Groups.Notifications;

// the members, the new one too, refresh the list of members
public sealed class MemberJoinedGroupHubHandler : HubEventHandler<MemberJoinedGroupIntegrationEvent>
{
    public MemberJoinedGroupHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(MemberJoinedGroupIntegrationEvent e)
    {
        var notification = new GroupMembersChangedNotification(e.GroupId, e.MemberId, GroupMemberChanges.Joined);

        yield return new HubNotification(nameof(GroupMembersChangedNotification), HubGroups.Clients(e.MemberIds),
            client => client.OnGroupMembersChanged(notification));
    }
}
