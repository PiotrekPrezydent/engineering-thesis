using Dara.Server.Apps.API.Common.Hubs;
using Dara.Server.Apps.API.Common.Notifications;
using Dara.Server.Modules.Orchestration.Integration;
using Dara.Shared.Contracts;
using Dara.Shared.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Server.Apps.API.Modules.Orchestration.Notifications;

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
