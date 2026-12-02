using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.Clients.Events;

public record UserClientRenamedDomainEvent(UserId UserId, ClientId ClientId, string Name) : DomainEventBase;
