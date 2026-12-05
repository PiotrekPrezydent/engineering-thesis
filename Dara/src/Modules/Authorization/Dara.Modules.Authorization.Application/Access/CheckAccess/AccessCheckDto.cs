namespace Dara.Modules.Authorization.Application.Access.CheckAccess;

// Via: the tuples from the object to the caller that allowed it, null when denied
public record AccessCheckDto(string PermissionCode, string ObjectId, bool Allowed, string? Via);