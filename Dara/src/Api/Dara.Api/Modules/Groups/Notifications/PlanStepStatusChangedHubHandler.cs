using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// the author follows the steps of its run
public sealed class PlanStepStatusChangedHubHandler : HubEventHandler<PlanStepStatusChangedIntegrationEvent>
{
    public PlanStepStatusChangedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(PlanStepStatusChangedIntegrationEvent e)
    {
        var notification = new PlanStepStatusChangedNotification(e.AgentRunId, e.ToolCallId, e.Number, e.Status);

        yield return new HubNotification(nameof(PlanStepStatusChangedNotification), [HubGroups.Client(e.AuthorId)],
            client => client.OnPlanStepStatusChanged(notification));
    }
}
