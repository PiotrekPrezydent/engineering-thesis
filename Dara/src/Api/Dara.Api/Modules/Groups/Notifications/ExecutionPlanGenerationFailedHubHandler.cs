using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// the author learns why there is no plan, the participants only that the run is over
public sealed class ExecutionPlanGenerationFailedHubHandler : HubEventHandler<ExecutionPlanGenerationFailedIntegrationEvent>
{
    public ExecutionPlanGenerationFailedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ExecutionPlanGenerationFailedIntegrationEvent e)
    {
        var notification = new ExecutionPlanGenerationFailedNotification(e.AgentRunId, e.Reason);

        yield return new HubNotification(nameof(ExecutionPlanGenerationFailedNotification), [HubGroups.Client(e.AuthorId)],
            client => client.OnExecutionPlanGenerationFailed(notification));

        var participants = e.ParticipantIds.Where(id => id != e.AuthorId).ToList();
        if (participants.Count == 0)
            yield break;

        var over = new AgentRunStatusChangedNotification(e.AgentRunId, AgentRunStatuses.PlanGenerationFailed);
        yield return new HubNotification(nameof(AgentRunStatusChangedNotification), HubGroups.Clients(participants), client => client.OnAgentRunStatusChanged(over));
    }
}
