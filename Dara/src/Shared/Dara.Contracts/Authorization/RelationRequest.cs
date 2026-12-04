namespace Dara.Contracts.Authorization;

// a grant or a revoke of a relation managed through the api (ADR-0035): the subject (SubjectType, SubjectId, e.g.
// identity.user and a user id) is in the relation (e.g. "admin") to the object (ObjectType, ObjectId, e.g.
// plugins.plugin_collection and its id); ids are guids in the form "D"
public record RelationRequest(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId);
