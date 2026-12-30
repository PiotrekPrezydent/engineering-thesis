using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Authorization.Integration.RelationTuples;

// a caller granted a relation of the object to the subject through the api or took it back; the host tells the subject,
// so it reads its lists again
public record RelationsChangedIntegrationEvent : IntegrationEventBase
{
    public string ObjectType { get; }
    public Guid ObjectId { get; }
    public string SubjectType { get; }
    public Guid SubjectId { get; }
    // set when the subject is everybody in this relation with it
    public string? SubjectRelation { get; }

    public RelationsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, string objectType, Guid objectId,
        string subjectType, Guid subjectId, string? subjectRelation) : base(eventId, occurredOn)
    {
        ObjectType = objectType;
        ObjectId = objectId;
        SubjectType = subjectType;
        SubjectId = subjectId;
        SubjectRelation = subjectRelation;
    }
}
