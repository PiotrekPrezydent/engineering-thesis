namespace Dara.Contracts.Authorization.Requests;

// puts the subject in the relation to the resource, e.g. plugin:{id}#reader@user:{id}; with SubjectRelation the subject
// is everybody in that relation with it (group:{id}#member); granting it again changes nothing
public record GrantRelationRequest(string ResourceType, Guid ResourceId, string Relation, string SubjectType, Guid SubjectId,
    string? SubjectRelation = null);
