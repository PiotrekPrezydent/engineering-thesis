using Dara.Api.Authentication;
using Dara.Api.Authorization;
using Dara.Modules.Groups.Application.Ports;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Hubs.Connections;

// the connections of the hub now: which client is connected (the port IClientConnections of Groups reads it) and
// which connections to close when a client is revoked. One instance per host, made by Program and given both to
// GroupsCompositionRoot and to the container of the host; it knows only the connections of this host instance
public sealed class ClientConnections : IClientConnections
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Connection> _connections = new();
    private readonly Dictionary<Guid, int> _countByClient = new();

    public void Connected(HubCallerContext context, ActingClient acting)
    {
        var clientId = context.User!.ClientId();
        lock (_lock)
        {
            if (!_connections.TryAdd(context.ConnectionId, new Connection(context, clientId, acting)))
                return;

            _countByClient[clientId] = _countByClient.GetValueOrDefault(clientId) + 1;
        }
    }

    public void Disconnected(string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.Remove(connectionId, out var connection))
                return;

            var count = _countByClient.GetValueOrDefault(connection.ClientId) - 1;
            if (count > 0)
                _countByClient[connection.ClientId] = count;
            else
                _countByClient.Remove(connection.ClientId);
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
        List<HubCallerContext> toAbort;
        lock (_lock)
        {
            toAbort = _connections.Values
                .Where(c => c.ClientId == clientId || c.Acting.ClientId == clientId)
                .Select(c => c.Context)
                .ToList();
        }

        foreach (var context in toAbort)
            context.Abort();

        return toAbort.Count;
    }

    private sealed record Connection(HubCallerContext Context, Guid ClientId, ActingClient Acting);
}
