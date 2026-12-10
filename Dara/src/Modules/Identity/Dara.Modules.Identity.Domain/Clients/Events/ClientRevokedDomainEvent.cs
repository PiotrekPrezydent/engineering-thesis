using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.Clients.Events;

public record ClientRevokedDomainEvent(UserId UserId, ClientId ClientId, ClientKind Kind) : DomainEventBase;
