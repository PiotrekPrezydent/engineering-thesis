using Dara.Api.Authentication;
using Dara.Api.Authorization;
using Dara.Api.Hubs.Connections;
using Dara.Api.Hubs.Delivery;
using Dara.Contracts.Hub;
using Dara.Contracts.Notifications;
using Dara.Modules.Identity.Application;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Hubs;

// every client connects, with the panel cookie or a client token (policy AnySession of MapDaraHub); the kind of the
// client does not matter here. The hub only sends: notifications of the modules, every command and query of a
// client goes over http. Each connection joins the groups of its client and its account
public class AppHub : Hub<IAppHubClient>
{
    private readonly ClientConnections _connections;
    private readonly RevokedClientsRegistry _revokedClients;
    private readonly EndedSignInsRegistry _endedSignIns;
    private readonly IIdentityModule _identity;
    private readonly HubDeliveryQueue _queue;
    private readonly ILogger<AppHub> _logger;

    public AppHub(ClientConnections connections, RevokedClientsRegistry revokedClients, EndedSignInsRegistry endedSignIns,
        IIdentityModule identity, HubDeliveryQueue queue, ILogger<AppHub> logger)
    {
        _connections = connections;
        _revokedClients = revokedClients;
        _endedSignIns = endedSignIns;
        _identity = identity;
        _queue = queue;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var clientId = Context.User!.ClientId();
        var userId = Context.User!.UserId();
        var acting = ActingClient.Of(Context.GetHttpContext()!);
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["ClientId"] = clientId, ["UserId"] = userId });

        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Client(clientId));
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.User(userId));
        // a connection acting for another client also gets the signals of that client
        if (acting.ClientId != clientId)
            await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Client(acting.ClientId));

        var isFirst = _connections.Connected(Context, acting);
        if (!await IsSessionValidAsync(acting))
        {
            _logger.LogInformation("{ConnectionId} closed, the session of client {ClientId} or the client it acts for ended while it connected", Context.ConnectionId, clientId);
            Context.Abort();
            return;
        }

        _logger.LogInformation("{ConnectionId} connected, client {ClientId}", Context.ConnectionId, clientId);
        if (isFirst)
            TellAccount(userId, clientId);

        await base.OnConnectedAsync();
    }

    // signalr removes the connection from its groups by itself
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var clientId = Context.User!.ClientId();
        var userId = Context.User!.UserId();
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["ClientId"] = clientId, ["UserId"] = userId });

        var wasLast = _connections.Disconnected(Context.ConnectionId);
        _logger.LogInformation("{ConnectionId} disconnected, client {ClientId}: {Reason}", Context.ConnectionId, clientId, exception?.Message ?? "closed");
        if (wasLast)
            TellAccount(userId, clientId);

        await base.OnDisconnectedAsync(exception);
    }

    // the members of its groups get no signal: in a big group every start of a server would send one from each to each
    private void TellAccount(Guid userId, Guid clientId)
    {
        var notification = new ClientConnectionChangedNotification(clientId);
        _queue.Enqueue(new HubNotification(nameof(ClientConnectionChangedNotification), [HubGroups.User(userId)],
            client => client.OnClientConnectionChanged(notification)));
    }

    // a sign-out or a revoke between the check of the request and Connected found no connection to close, so the
    // session and the acting client are checked once more when the connection is already known
    private async Task<bool> IsSessionValidAsync(ActingClient acting)
    {
        if (_revokedClients.IsRevoked(acting.ClientId))
            return false;

        var user = Context.User!;
        if (user.IsPanel())
            return await _identity.AuthenticatePanelSignInAsync(user.PanelSignInId()) is not null;

        return !_revokedClients.IsRevoked(user.ClientId()) && !_endedSignIns.IsEnded(user.ClientId(), user.SignedInAt());
    }
}
