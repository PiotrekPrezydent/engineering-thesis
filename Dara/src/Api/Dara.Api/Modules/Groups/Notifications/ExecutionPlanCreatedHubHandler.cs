using Dara.Api.Hubs;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Notifications;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Api.Modules.Groups.Notifications;

// only the author decides about the plan; it reads the plan over http
public sealed class ExecutionPlanCreatedHubHandler : HubEventHandler<ExecutionPlanCreatedIntegrationEvent>
{
    public ExecutionPlanCreatedHubHandler(HubDeliveryQueue queue) : base(queue)
    {
    }

    protected override IEnumerable<HubDelivery> Deliveries(ExecutionPlanCreatedIntegrationEvent e)
    {
        var notification = new ExecutionPlanCreatedNotification(e.AgentRunId);

        yield return new HubNotification(nameof(ExecutionPlanCreatedNotification), [HubGroups.Client(e.AuthorId)],
            client => client.OnExecutionPlanCreated(notification));
    }
}
