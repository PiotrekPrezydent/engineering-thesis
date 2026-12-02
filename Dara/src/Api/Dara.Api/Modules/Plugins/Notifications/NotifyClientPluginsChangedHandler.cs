using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Plugins.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Plugins.Notifications;

// only a signal: the client reads its plugins over http, downloads what it lacks and confirms it
public class NotifyClientPluginsChangedHandler : IHubNotificationHandler<ClientPluginsChangedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;

    public NotifyClientPluginsChangedHandler(IHubContext<AppHub, IAppHubClient> context)
    {
        _context = context;
    }

    public async Task HandleAsync(ClientPluginsChangedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        await _context.Clients.Group(HubGroups.Client(notification.ClientId))
            .OnClientPluginsChanged(new ClientPluginsChangedNotification(notification.ClientId));
    }
}
