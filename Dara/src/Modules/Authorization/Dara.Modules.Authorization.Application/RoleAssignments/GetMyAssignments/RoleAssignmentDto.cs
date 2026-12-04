namespace Dara.Modules.Authorization.Application.RoleAssignments.GetMyAssignments;

// ObjectId "*": on every entity of the type (a global role)
public record RoleAssignmentDto(Guid SubjectId, string RoleCode, string ObjectType, string ObjectId, List<string> PermissionCodes);
