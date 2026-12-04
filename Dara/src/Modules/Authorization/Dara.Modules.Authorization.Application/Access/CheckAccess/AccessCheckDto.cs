namespace Dara.Modules.Authorization.Application.Access.CheckAccess;

// Via: the additional role or the access path that allowed it, null when denied
public record AccessCheckDto(string PermissionCode, string ObjectId, bool Allowed, string? Via);
