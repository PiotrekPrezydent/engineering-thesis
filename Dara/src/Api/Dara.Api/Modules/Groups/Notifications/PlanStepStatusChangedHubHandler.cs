using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// the author and the participants follow the steps of the run
public sealed class PlanStepStatusChangedHubHandler : HubEventHandler<PlanStepStatusChangedIntegrationEvent>
{
    public PlanStepStatusChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(PlanStepStatusChangedIntegrationEvent e)
    {
        var notification = new PlanStepStatusChangedNotification(e.AgentRunId, e.ToolCallId, e.Number, e.Status);

        yield return new HubNotification(nameof(PlanStepStatusChangedNotification), HubGroups.Clients(new[] { e.AuthorId }.Concat(e.ParticipantIds).Distinct()),
            client => client.OnPlanStepStatusChanged(notification));
    }
}
