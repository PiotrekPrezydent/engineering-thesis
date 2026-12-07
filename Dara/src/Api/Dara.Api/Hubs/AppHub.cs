using Dara.Api.Authentication;
using Dara.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Hubs;

// a client token only (claims sub and client); an account cookie gets 403 at the negotiation. The hub only sends:
// notifications and calls of the server; every command and query of a client goes over http.
// Each connection joins the groups of its client and its account
[Authorize(Policy = AuthPolicies.Client)]
public class AppHub : Hub<IAppHubClient>
{
    private readonly ILogger<AppHub> _logger;

    public AppHub(ILogger<AppHub> logger)
    {
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var clientId = Context.User!.ClientId();
        var userId = Context.User!.UserId();
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["ClientId"] = clientId, ["UserId"] = userId });

        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Client(clientId));
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.User(userId));

        _logger.LogInformation("{ConnectionId} connected, client {ClientId}", Context.ConnectionId, clientId);

        await base.OnConnectedAsync();
    }

    // signalr removes the connection from its groups by itself
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var clientId = Context.User!.ClientId();
        var userId = Context.User!.UserId();
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["ClientId"] = clientId, ["UserId"] = userId });

        _logger.LogInformation("{ConnectionId} disconnected, client {ClientId}: {Reason}", Context.ConnectionId, clientId, exception?.Message ?? "closed");

        await base.OnDisconnectedAsync(exception);
    }
}
