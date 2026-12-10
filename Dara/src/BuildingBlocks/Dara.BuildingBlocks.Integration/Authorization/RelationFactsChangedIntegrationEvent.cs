namespace Dara.BuildingBlocks.Integration.Authorization;

// relation facts of one domain event; SourceSequence orders the events of one module, so a receiver can drop
// a fact older than the one it already applied
public record RelationFactsChangedIntegrationEvent : IntegrationEventBase
{
    public string Module { get; init; }
    public long SourceSequence { get; init; }
    public IReadOnlyList<RelationFactData> Facts { get; init; }

    public RelationFactsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, string module, long sourceSequence, IReadOnlyList<RelationFactData> facts)
        : base(eventId, occurredOn)
    {
        Module = module;
        SourceSequence = sourceSequence;
        Facts = facts;
    }
}
