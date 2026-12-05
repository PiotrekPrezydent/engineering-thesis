namespace Dara.Contracts.Authorization;

// GET /authorization/check: whether the caller holds the permission on the entity and, when it does, the path of
// tuples that gives it (e.g. "groups.group:{id}#owner@identity.client:{id}")
public record AccessCheckSnapshot(string PermissionCode, string ObjectId, bool Allowed, string? Via);