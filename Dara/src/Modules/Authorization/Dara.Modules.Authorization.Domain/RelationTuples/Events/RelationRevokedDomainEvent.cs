using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Events;

// a caller took the relation back through the api; a fact of a module does not raise it
public record RelationRevokedDomainEvent(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId) : DomainEventBase;
