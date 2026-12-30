using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.MemberToolCalls;

namespace Dara.Api.Modules.Groups.Notifications;

// a signal to the executing client, which stops the call
public sealed class ToolCallWithdrawnHubHandler : HubEventHandler<ToolCallWithdrawnIntegrationEvent>
{
    public ToolCallWithdrawnHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ToolCallWithdrawnIntegrationEvent e)
    {
        var notification = new ToolCallWithdrawnNotification(e.ToolCallId);

        yield return new HubNotification(nameof(ToolCallWithdrawnNotification), [HubGroups.Client(e.MemberId)],
            client => client.OnToolCallWithdrawn(notification));
    }
}
