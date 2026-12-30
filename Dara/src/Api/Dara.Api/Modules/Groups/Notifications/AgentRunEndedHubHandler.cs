using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// Completed, Failed or Cancelled, to the author and the participants
public sealed class AgentRunEndedHubHandler : HubEventHandler<AgentRunEndedIntegrationEvent>
{
    public AgentRunEndedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(AgentRunEndedIntegrationEvent e)
    {
        var notification = new AgentRunEndedNotification(e.AgentRunId, e.Status, e.FailureReason);

        yield return new HubNotification(nameof(AgentRunEndedNotification), HubGroups.Clients(new[] { e.AuthorId }.Concat(e.ParticipantIds).Distinct()),
            client => client.OnAgentRunEnded(notification));
    }
}
