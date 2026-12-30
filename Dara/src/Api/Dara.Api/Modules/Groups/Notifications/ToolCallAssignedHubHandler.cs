using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.MemberToolCalls;

namespace Dara.Api.Modules.Groups.Notifications;

// a signal to the executing client, which reads its inbox over http
public sealed class ToolCallAssignedHubHandler : HubEventHandler<ToolCallAssignedIntegrationEvent>
{
    public ToolCallAssignedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ToolCallAssignedIntegrationEvent e)
    {
        var notification = new ToolCallAssignedNotification(e.ToolCallId, e.AgentRunId);

        yield return new HubNotification(nameof(ToolCallAssignedNotification), [HubGroups.Client(e.MemberId)],
            client => client.OnToolCallAssigned(notification));
    }
}
