namespace Dara.BuildingBlocks.Integration.Authorization;

// an entity is gone for good (a revoked client, a removed plugin): every tuple with it as the object or the subject
// disappears
public record EntityRemovedIntegrationEvent : IntegrationEventBase
{
    public string EntityType { get; }
    public string EntityId { get; }

    public EntityRemovedIntegrationEvent(Guid eventId, DateTime occurredOn, string entityType, string entityId) : base(eventId, occurredOn)
    {
        EntityType = entityType;
        EntityId = entityId;
    }
}
