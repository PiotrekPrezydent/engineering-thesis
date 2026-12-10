namespace Dara.Contracts.Authorization.Responses;

// the subject is in the relation to the resource, e.g. group:{id}#owner@member:{id}
public record RelationTupleResponse(string ResourceType, Guid ResourceId, string Relation, string SubjectType, Guid SubjectId);
