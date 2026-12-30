using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Events;

// a caller took the relation back through the api
public record RelationRevokedDomainEvent(ObjectReference Object, string Relation, SubjectReference Subject) : DomainEventBase;
