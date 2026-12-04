namespace Dara.Contracts.Authorization;

// a grant or a revoke of an additional role (ADR-0035): the subject is the client that gets it, the entity type follows
// from the role; ObjectId: the id of the entity (a guid in the form "D")
public record RoleAssignmentRequest(Guid SubjectId, string RoleCode, string ObjectId);
