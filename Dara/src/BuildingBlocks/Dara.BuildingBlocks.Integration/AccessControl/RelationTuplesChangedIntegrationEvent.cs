namespace Dara.BuildingBlocks.Integration.AccessControl;

// the relations a module changed in one domain event, in their order; only authorization listens
public record RelationTuplesChangedIntegrationEvent : IntegrationEventBase
{
    public IReadOnlyList<RelationChange> Changes { get; }

    public RelationTuplesChangedIntegrationEvent(Guid eventId, DateTime occurredOn, IReadOnlyList<RelationChange> changes) : base(eventId, occurredOn)
    {
        Changes = changes;
    }
}
