namespace Dara.BuildingBlocks.Integration.Authorization;

// the facts of relations between entities that Authorization keeps as relation tuples ("object#relation@subject", e.g.
// "Groups.Group:g1#member@Groups.Member:m7"); a module publishes them from the handler of its own domain event when the
// state of its entities changes; which roles a relation gives says the schema the modules declare, never the event;
// Authorization subscribes and publishes nothing back (ADR-0035)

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
