namespace Dara.Contracts.Authorization;

// PermissionCodes: every permission of the role, of its subordinate roles too; ManageableRoleCodes: the roles its
// holder may grant and revoke as additional roles on the same entity
public record RoleSnapshot(string Code, string EntityType, string Module, IReadOnlyList<string> PermissionCodes, IReadOnlyList<string> ManageableRoleCodes);
