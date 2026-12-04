namespace Dara.BuildingBlocks.Integration.Authorization;

// the relation holds no more (a member left the group); an event for a missing tuple changes nothing
public record RelationRemovedIntegrationEvent : IntegrationEventBase
{
    public string ObjectType { get; }
    public string ObjectId { get; }
    public string Relation { get; }
    public string SubjectType { get; }
    public string SubjectId { get; }

    public RelationRemovedIntegrationEvent(Guid eventId, DateTime occurredOn, string objectType, string objectId, string relation,
        string subjectType, string subjectId) : base(eventId, occurredOn)
    {
        ObjectType = objectType;
        ObjectId = objectId;
        Relation = relation;
        SubjectType = subjectType;
        SubjectId = subjectId;
    }
}
