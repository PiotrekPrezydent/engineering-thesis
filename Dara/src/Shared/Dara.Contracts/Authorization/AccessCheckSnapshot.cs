namespace Dara.Contracts.Authorization;

// GET /authorization/check: whether the caller holds the permission on the entity and, when it does, the way that
// gives it (an additional role, or the relations from the caller to the entity)
public record AccessCheckSnapshot(string PermissionCode, string ObjectId, bool Allowed, string? Via);
