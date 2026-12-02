using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Orchestration.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Orchestration.Notifications;

// the author follows the approved plan step by step
public class NotifyPlanStepStatusChangedHandler : IHubNotificationHandler<PlanStepStatusChangedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;

    public NotifyPlanStepStatusChangedHandler(IHubContext<AppHub, IAppHubClient> context)
    {
        _context = context;
    }

    public async Task HandleAsync(PlanStepStatusChangedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var client = _context.Clients.Group(HubGroups.Client(notification.AuthorId));

        await client.OnPlanStepStatusChanged(new PlanStepStatusChangedNotification(notification.AgentRunId, notification.GroupId,
            notification.StepId, notification.Number, notification.Status));
    }
}
