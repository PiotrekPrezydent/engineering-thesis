using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.Clients.Events;

// every client, the main client of a new account too
public record ClientRegisteredDomainEvent(
    UserId UserId,
    ClientId ClientId,
    ClientKind Kind,
    string Name,
    ClientDeviceType DeviceType,
    bool IsMain) : DomainEventBase;
