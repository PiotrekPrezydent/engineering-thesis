using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.Clients.Events;

// a client of the hub only; the panel client of an account gives PanelClientCreatedDomainEvent
public record UserClientRegisteredDomainEvent(UserId UserId, ClientId ClientId, string Name, ClientType Type) : DomainEventBase;
