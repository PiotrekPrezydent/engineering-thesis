namespace Dara.Modules.Authorization.Domain.RoleAssignments;

public interface IRoleAssignmentChecker
{
    bool IsAssigned(string subjectId, string roleCode, string objectId);
}
