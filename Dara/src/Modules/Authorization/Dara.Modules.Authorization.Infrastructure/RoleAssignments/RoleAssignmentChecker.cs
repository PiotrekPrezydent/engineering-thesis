using Dara.Modules.Authorization.Domain.RoleAssignments;

namespace Dara.Modules.Authorization.Infrastructure.RoleAssignments;

public class RoleAssignmentChecker : IRoleAssignmentChecker
{
    private readonly AuthorizationContext _context;

    public RoleAssignmentChecker(AuthorizationContext context)
    {
        _context = context;
    }

    public bool IsAssigned(string subjectId, string roleCode, string objectId)
    {
        return _context.RoleAssignments.Any(a => a.SubjectId == subjectId && a.RoleCode == roleCode && a.ObjectId == objectId);
    }
}
