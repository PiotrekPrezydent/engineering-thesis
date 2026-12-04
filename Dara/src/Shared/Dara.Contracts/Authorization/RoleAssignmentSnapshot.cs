namespace Dara.Contracts.Authorization;

// an additional role of the caller; ObjectId: the id of the entity, "*" for every entity of the type (the seed only)
public record RoleAssignmentSnapshot(Guid SubjectId, string RoleCode, string EntityType, string ObjectId, IReadOnlyList<string> PermissionCodes);
