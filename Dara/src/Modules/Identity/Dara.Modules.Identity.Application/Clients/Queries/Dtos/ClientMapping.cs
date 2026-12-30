using Dara.Modules.Identity.Domain.Clients;

namespace Dara.Modules.Identity.Application.Clients.Queries.Dtos;

internal static class ClientMapping
{
    public static ClientDto ToDto(this Client client)
    {
        return new ClientDto(
            client.Id.Value,
            client.UserId.Value,
            client.Kind.ToString(),
            client.IsMain,
            client.Name,
            client.DeviceType.ToString(),
            client.IsRevoked,
            client.RegisteredAt,
            client.RevokedAt);
    }
}
