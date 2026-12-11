namespace Dara.Contracts.Authorization.Responses;

// the subject is in the relation to the resource, e.g. group:{id}#owner@member:{id}; with SubjectRelation the subject is
// everybody in that relation with it
public record RelationTupleResponse(string ResourceType, Guid ResourceId, string Relation, string SubjectType, Guid SubjectId,
    string? SubjectRelation = null);
