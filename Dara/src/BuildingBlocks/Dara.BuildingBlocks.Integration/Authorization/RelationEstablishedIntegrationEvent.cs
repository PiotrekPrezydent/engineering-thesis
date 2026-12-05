namespace Dara.BuildingBlocks.Integration.Authorization;

// the facts of relations between entities that Authorization keeps as relation tuples ("object#relation@subject", e.g.
// "groups.group:g1#member@identity.client:c7"); a module publishes them after its own domain events, as its access
// policy marks them; what a relation gives says the policy, never the event; Authorization publishes nothing back

// the relation holds from now on; a repeated event changes nothing
public record RelationEstablishedIntegrationEvent : IntegrationEventBase
{
    public string ObjectType { get; }
    public string ObjectId { get; }
    public string Relation { get; }
    public string SubjectType { get; }
    public string SubjectId { get; }

    public RelationEstablishedIntegrationEvent(Guid eventId, DateTime occurredOn, string objectType, string objectId, string relation,
        string subjectType, string subjectId) : base(eventId, occurredOn)
    {
        ObjectType = objectType;
        ObjectId = objectId;
        Relation = relation;
        SubjectType = subjectType;
        SubjectId = subjectId;
    }
}
