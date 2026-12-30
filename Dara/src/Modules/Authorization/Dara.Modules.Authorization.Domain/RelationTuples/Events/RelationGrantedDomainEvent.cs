using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Events;

// a caller granted the relation through the api
public record RelationGrantedDomainEvent(ObjectReference Object, string Relation, SubjectReference Subject) : DomainEventBase;
