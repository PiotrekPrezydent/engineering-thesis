namespace Dara.BuildingBlocks.Integration.AccessControl;

// the relations a module changed in one domain event, in their order; only authorization listens
public record RelationTuplesChangedIntegrationEvent : IntegrationEventBase
{
    // grows with every change the module made, an older change can come after a newer one
    public long SourceSequence { get; }

    public IReadOnlyList<RelationChange> Changes { get; }

    public RelationTuplesChangedIntegrationEvent(Guid eventId, DateTime occurredOn, long sourceSequence, IReadOnlyList<RelationChange> changes) : base(eventId, occurredOn)
    {
        SourceSequence = sourceSequence;
        Changes = changes;
    }
}
