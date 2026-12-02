using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Identity.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Identity.Notifications;

public class NotifyClientRenamedHandler : IHubNotificationHandler<UserClientRenamedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;

    public NotifyClientRenamedHandler(IHubContext<AppHub, IAppHubClient> context)
    {
        _context = context;
    }

    // only the connections of the client; members of its groups are told in TASK-ENG-030 and 032
    public async Task HandleAsync(UserClientRenamedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var client = _context.Clients.Group(HubGroups.Client(notification.ClientId));

        await client.OnClientRenamed(new ClientRenamedNotification(notification.ClientId, notification.NewName));
    }
}
