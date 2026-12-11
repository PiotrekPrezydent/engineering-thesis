using Dara.Api.Authentication;
using Dara.Api.Authorization;
using Dara.Api.Hubs.Connections;
using Dara.Contracts.Hub;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Hubs;

// every client connects, with the panel cookie or a client token (policy AnySession of MapDaraHub); the kind of the
// client does not matter here. The hub only sends: notifications of the modules, every command and query of a
// client goes over http. Each connection joins the groups of its client and its account
public class AppHub : Hub<IAppHubClient>
{
    private readonly ClientConnections _connections;
    private readonly ILogger<AppHub> _logger;

    public AppHub(ClientConnections connections, ILogger<AppHub> logger)
    {
        _connections = connections;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var clientId = Context.User!.ClientId();
        var userId = Context.User!.UserId();
        var acting = Context.GetHttpContext()?.Features.Get<ActingClient>() ?? new ActingClient(clientId, userId);
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["ClientId"] = clientId, ["UserId"] = userId });

        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Client(clientId));
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.User(userId));
        // a connection acting for another client also gets the signals of that client (with X-Act-As, later)
        if (acting.ClientId != clientId)
            await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Client(acting.ClientId));

        _connections.Connected(Context, acting);
        _logger.LogInformation("{ConnectionId} connected, client {ClientId}", Context.ConnectionId, clientId);

        await base.OnConnectedAsync();
    }

    // signalr removes the connection from its groups by itself
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var clientId = Context.User!.ClientId();
        var userId = Context.User!.UserId();
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["ClientId"] = clientId, ["UserId"] = userId });

        _connections.Disconnected(Context.ConnectionId);
        _logger.LogInformation("{ConnectionId} disconnected, client {ClientId}: {Reason}", Context.ConnectionId, clientId, exception?.Message ?? "closed");

        await base.OnDisconnectedAsync(exception);
    }
}
