using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// approval and rejection of the plan, to the author and the participants
public sealed class AgentRunStatusChangedHubHandler : HubEventHandler<AgentRunStatusChangedIntegrationEvent>
{
    public AgentRunStatusChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(AgentRunStatusChangedIntegrationEvent e)
    {
        var notification = new AgentRunStatusChangedNotification(e.AgentRunId, e.Status);

        yield return new HubNotification(nameof(AgentRunStatusChangedNotification), HubGroups.Clients(new[] { e.AuthorId }.Concat(e.ParticipantIds).Distinct()),
            client => client.OnAgentRunStatusChanged(notification));
    }
}
