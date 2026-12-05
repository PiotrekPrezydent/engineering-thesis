using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Identity.Integration;

// a new account and its panel client (one per account, created with it); the panel client is the main panel of the
// account in Authorization; it is not a client of the hub, no UserClientRegistered follows for it
public record NewUserCreatedIntegrationEvent : IntegrationEventBase
{
    public Guid CreatedUserId { get; }

    public Guid PanelClientId { get; }

    public NewUserCreatedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid createdUserId, Guid panelClientId) : base(eventId, occurredOn)
    {
        CreatedUserId = createdUserId;
        PanelClientId = panelClientId;
    }
}
