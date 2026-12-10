using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Events;

// a caller granted the relation through the api
public record RelationGrantedDomainEvent(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId, string? SubjectRelation)
    : DomainEventBase;
