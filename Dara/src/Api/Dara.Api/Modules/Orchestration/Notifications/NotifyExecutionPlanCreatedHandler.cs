using Dara.Api.Modules.Orchestration;
using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Orchestration.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Orchestration.Notifications;

// the plan goes only to its author, the only one who can approve or reject it
public class NotifyExecutionPlanCreatedHandler : IHubNotificationHandler<ExecutionPlanCreatedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;

    public NotifyExecutionPlanCreatedHandler(IHubContext<AppHub, IAppHubClient> context)
    {
        _context = context;
    }

    public async Task HandleAsync(ExecutionPlanCreatedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var client = _context.Clients.Group(HubGroups.Client(notification.AuthorId));
        var steps = notification.Steps.Select(s => s.ToSnapshot()).ToList();

        await client.OnExecutionPlanCreated(new ExecutionPlanCreatedNotification(notification.AgentRunId, notification.GroupId, steps));
    }
}