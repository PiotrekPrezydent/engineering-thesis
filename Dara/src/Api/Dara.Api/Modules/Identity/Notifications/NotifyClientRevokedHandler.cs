using Dara.Api.Common.Authentication;
using Dara.Api.Common.Hubs;
using Dara.Api.Common.Presence;
using Dara.Api.Common.Notifications;
using Dara.Modules.Identity.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Identity.Notifications;

// from now on the access token of the client is refused; its open connections are told and then closed, so the
// client signs out at once instead of when its token expires
public class NotifyClientRevokedHandler : IHubNotificationHandler<UserClientRevokedIntegrationEvent>
{
    private readonly IHubContext<AppHub, IAppHubClient> _context;
    private readonly RevokedClientsRegistry _revokedClients;
    private readonly ClientPresenceTracker _presence;

    public NotifyClientRevokedHandler(IHubContext<AppHub, IAppHubClient> context, RevokedClientsRegistry revokedClients, ClientPresenceTracker presence)
    {
        _context = context;
        _revokedClients = revokedClients;
        _presence = presence;
    }

    public async Task HandleAsync(UserClientRevokedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        _revokedClients.Add(notification.ClientId);

        var client = _context.Clients.Group(HubGroups.Client(notification.ClientId));
        await client.OnClientRevoked(new ClientRevokedNotification(notification.ClientId));

        _presence.CloseAll(notification.ClientId);
    }
}
