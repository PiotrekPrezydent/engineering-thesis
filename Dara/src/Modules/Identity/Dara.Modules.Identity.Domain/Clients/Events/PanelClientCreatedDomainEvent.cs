using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.Clients.Events;

// the new account and its panel client, created together; the application publishes the new account with the id of
// its panel, the main panel of the account (identity.user#main_panel)
public record PanelClientCreatedDomainEvent(UserId UserId, ClientId ClientId) : DomainEventBase;
