using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Identity.Domain.Clients;

namespace Dara.Modules.Identity.Domain.Users.Events;

public record UserRegisteredDomainEvent(UserId UserId, ClientId MainClientId) : DomainEventBase;
