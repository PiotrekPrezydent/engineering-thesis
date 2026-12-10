using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.Queries.Dtos;

// Kind is PluginHost or Basic, ClientDeviceType is Pc, Phone, Tablet, Watch or Other
public record ClientDto(
    Guid ClientId,
    Guid UserId,
    string Kind,
    bool IsMain,
    string Name,
    string ClientDeviceType,
    bool IsRevoked,
    DateTime RegisteredAt,
    DateTime? RevokedAt);
