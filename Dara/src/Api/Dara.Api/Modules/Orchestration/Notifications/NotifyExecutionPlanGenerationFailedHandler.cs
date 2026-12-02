using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Orchestration.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Orchestration.Notifications;

public class NotifyExecutionPlanGenerationFailedHandler : IHubNotificationHandler<ExecutionPlanGenerationFailedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;

    public NotifyExecutionPlanGenerationFailedHandler(IHubContext<AppHub, IAppHubClient> context)
    {
        _context = context;
    }

    public async Task HandleAsync(ExecutionPlanGenerationFailedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var client = _context.Clients.Group(HubGroups.Client(notification.AuthorId));

        await client.OnExecutionPlanGenerationFailed(new ExecutionPlanGenerationFailedNotification(notification.AgentRunId, notification.GroupId, notification.Reason));
    }
}