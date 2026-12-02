using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Orchestration.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Orchestration.Notifications;

public class NotifyAgentRunStartedHandler : IHubNotificationHandler<AgentRunStartedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;

    public NotifyAgentRunStartedHandler(IHubContext<AppHub, IAppHubClient> context)
    {
        _context = context;
    }

    public async Task HandleAsync(AgentRunStartedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var client = _context.Clients.Group(HubGroups.Client(notification.AuthorId));

        await client.OnAgentRunStarted(new AgentRunStartedNotification(notification.AgentRunId, notification.GroupId, notification.MessageId));
    }
}