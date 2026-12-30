using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// the author and the participants learn the run of the prompt
public sealed class AgentRunStartedHubHandler : HubEventHandler<AgentRunStartedIntegrationEvent>
{
    public AgentRunStartedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(AgentRunStartedIntegrationEvent e)
    {
        var notification = new AgentRunStartedNotification(e.AgentRunId, e.GroupId, e.MessageId);

        yield return new HubNotification(nameof(AgentRunStartedNotification), HubGroups.Clients(new[] { e.AuthorId }.Concat(e.ParticipantIds).Distinct()),
            client => client.OnAgentRunStarted(notification));
    }
}
