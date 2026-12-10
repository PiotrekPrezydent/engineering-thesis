namespace Dara.Contracts.Authorization.Requests;

// puts the subject in the relation to the resource, e.g. plugin:{id}#reader@user:{id}; granting it again changes nothing
public record GrantRelationRequest(string ResourceType, Guid ResourceId, string Relation, string SubjectType, Guid SubjectId);
