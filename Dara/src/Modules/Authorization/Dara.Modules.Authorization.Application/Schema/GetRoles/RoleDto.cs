namespace Dara.Modules.Authorization.Application.Schema.GetRoles;

// PermissionCodes: every permission of the role, those of its subordinates too; ManageableRoleCodes: the roles its
// holder grants and revokes on the same entity
public record RoleDto(string Code, string EntityType, string Module, List<string> PermissionCodes, List<string> ManageableRoleCodes);
