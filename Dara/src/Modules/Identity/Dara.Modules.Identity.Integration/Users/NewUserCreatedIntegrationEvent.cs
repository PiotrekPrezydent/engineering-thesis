using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Identity.Integration.Users;

// a new account and its main client, created with it; ClientRegistered comes for the main client too
public record NewUserCreatedIntegrationEvent : IntegrationEventBase
{
    public Guid CreatedUserId { get; }
    public Guid MainClientId { get; }

    public NewUserCreatedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid createdUserId, Guid mainClientId) : base(eventId, occurredOn)
    {
        CreatedUserId = createdUserId;
        MainClientId = mainClientId;
    }
}
