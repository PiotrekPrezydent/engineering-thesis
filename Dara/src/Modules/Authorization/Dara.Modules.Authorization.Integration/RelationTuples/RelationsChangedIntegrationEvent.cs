using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Authorization.Integration.RelationTuples;

// a caller granted a relation through the api (IsGranted) or took it back; the host tells the subject, so it reads its
// lists again
public record RelationsChangedIntegrationEvent : IntegrationEventBase
{
    public string ObjectType { get; }
    public Guid ObjectId { get; }
    public string Relation { get; }
    public string SubjectType { get; }
    public Guid SubjectId { get; }
    // set when the subject is everybody in this relation with it
    public string? SubjectRelation { get; }
    public bool IsGranted { get; }

    public RelationsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, string objectType, Guid objectId, string relation,
        string subjectType, Guid subjectId, string? subjectRelation, bool isGranted) : base(eventId, occurredOn)
    {
        ObjectType = objectType;
        ObjectId = objectId;
        Relation = relation;
        SubjectType = subjectType;
        SubjectId = subjectId;
        SubjectRelation = subjectRelation;
        IsGranted = isGranted;
    }
}
