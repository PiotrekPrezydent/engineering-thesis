using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Orchestration.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Orchestration.Notifications;

// the author learns how the approved plan ended
public class NotifyAgentRunEndedHandler : IHubNotificationHandler<AgentRunEndedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;

    public NotifyAgentRunEndedHandler(IHubContext<AppHub, IAppHubClient> context)
    {
        _context = context;
    }

    public async Task HandleAsync(AgentRunEndedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var client = _context.Clients.Group(HubGroups.Client(notification.AuthorId));

        await client.OnAgentRunEnded(new AgentRunEndedNotification(notification.AgentRunId, notification.GroupId, notification.Status,
            notification.FailureReason));
    }
}
