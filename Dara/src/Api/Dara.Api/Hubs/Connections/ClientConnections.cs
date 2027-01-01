using Dara.Api.Authentication;
using Dara.Api.Authorization;
using Dara.Modules.Groups.Application.Ports;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Hubs.Connections;

// the connections of the hub now: which client is connected (the port IClientConnections of Groups reads it) and
// which connections to close when a client is revoked, a sign-in ends or the password changes. One instance per
// host, made by Program and given both to GroupsCompositionRoot and to the container of the host; it knows only the
// connections of this host instance
public sealed class ClientConnections : IClientConnections
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Connection> _connections = new();
    private readonly Dictionary<Guid, int> _countByClient = new();

    // true for the first connection of the client
    public bool Connected(HubCallerContext context, ActingClient acting)
    {
        var user = context.User!;
        var clientId = user.ClientId();
        Guid? panelSignInId = user.IsPanel() ? user.PanelSignInId() : null;
        lock (_lock)
        {
            if (!_connections.TryAdd(context.ConnectionId, new Connection(context, clientId, panelSignInId, acting)))
                return false;

            return (_countByClient[clientId] = _countByClient.GetValueOrDefault(clientId) + 1) == 1;
        }
    }

    // true for the last connection of the client
    public bool Disconnected(string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.Remove(connectionId, out var connection))
                return false;

            var count = _countByClient.GetValueOrDefault(connection.ClientId) - 1;
            if (count > 0)
                _countByClient[connection.ClientId] = count;
            else
                _countByClient.Remove(connection.ClientId);

            return count <= 0;
        }
    }

    public bool IsConnected(Guid clientId)
    {
        lock (_lock)
        {
            return _countByClient.ContainsKey(clientId);
        }
    }

    // closes every connection of the client and every connection acting for it; signalr does not check the session
    // again during a connection. Returns how many it closed
    public int Abort(Guid clientId)
    {
        return Abort(c => c.ClientId == clientId || c.Acting.ClientId == clientId);
    }

    // closes the connections the client opened itself, when its sign-in ends; the panel acting for it stays connected
    public int AbortOwn(Guid clientId)
    {
        return Abort(c => c.ClientId == clientId);
    }

    // closes the connections of one sign-in of the panel (every tab of that browser); other browsers of the account stay
    public int AbortPanelSignIn(Guid panelSignInId)
    {
        return Abort(c => c.PanelSignInId == panelSignInId);
    }

    // after a change of the password: the connections of every other browser of the account, clientId is its main client
    public int AbortOtherPanelSignIns(Guid clientId, Guid keptPanelSignInId)
    {
        return Abort(c => c.ClientId == clientId && c.PanelSignInId != keptPanelSignInId);
    }

    private int Abort(Func<Connection, bool> matches)
    {
        List<HubCallerContext> toAbort;
        lock (_lock)
        {
            toAbort = _connections.Values
                .Where(matches)
                .Select(c => c.Context)
                .ToList();
        }

        foreach (var context in toAbort)
            context.Abort();

        return toAbort.Count;
    }

    // PanelSignInId only for a connection with the panel cookie
    private sealed record Connection(HubCallerContext Context, Guid ClientId, Guid? PanelSignInId, ActingClient Acting);
}
