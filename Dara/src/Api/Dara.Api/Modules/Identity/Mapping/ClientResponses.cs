using Dara.Api.Hubs.Connections;
using Dara.Contracts.Identity.Responses;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Results;

namespace Dara.Api.Modules.Identity.Mapping;

public static class ClientResponses
{
    // IsConnected: whether the client has a hub connection of its own now (the module does not know it)
    public static ClientResponse ToResponse(this ClientDto client, ClientConnections connections)
    {
        return new ClientResponse(
            client.ClientId,
            client.UserId,
            client.Kind,
            client.IsMain,
            client.Name,
            client.ClientDeviceType,
            client.IsRevoked,
            client.RegisteredAt,
            client.RevokedAt,
            connections.IsConnected(client.ClientId));
    }

    // only for a result that succeeded
    public static ClientCodeResponse ToResponse(this ClientCodeResult result)
    {
        return new ClientCodeResponse(result.Code!, result.ExpiresAt!.Value);
    }
}
