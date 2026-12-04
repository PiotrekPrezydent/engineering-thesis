namespace Dara.BuildingBlocks.Integration.Authorization;

// an entity is gone for good (a revoked client, a removed plugin): every tuple with it as the object or the subject
// disappears, the tuples of its projections in other modules (the same id) too, every additional role on it and, for
// a client, every additional role it held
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
