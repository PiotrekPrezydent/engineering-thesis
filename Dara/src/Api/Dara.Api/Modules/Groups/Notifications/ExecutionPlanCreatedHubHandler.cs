using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// the author decides about the plan and the participants see it; both read it over http
public sealed class ExecutionPlanCreatedHubHandler : HubEventHandler<ExecutionPlanCreatedIntegrationEvent>
{
    public ExecutionPlanCreatedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ExecutionPlanCreatedIntegrationEvent e)
    {
        var notification = new ExecutionPlanCreatedNotification(e.AgentRunId);

        yield return new HubNotification(nameof(ExecutionPlanCreatedNotification), HubGroups.Clients(new[] { e.AuthorId }.Concat(e.ParticipantIds).Distinct()),
            client => client.OnExecutionPlanCreated(notification));
    }
}
