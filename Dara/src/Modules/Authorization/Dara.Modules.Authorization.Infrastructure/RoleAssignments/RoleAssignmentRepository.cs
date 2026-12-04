using Dara.Modules.Authorization.Domain.RoleAssignments;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RoleAssignments;

public class RoleAssignmentRepository : IRoleAssignmentRepository
{
    private readonly AuthorizationContext _context;

    public RoleAssignmentRepository(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<RoleAssignment?> FindAsync(string subjectId, string roleCode, string objectId)
    {
        return await _context.RoleAssignments.FirstOrDefaultAsync(a => a.SubjectId == subjectId && a.RoleCode == roleCode && a.ObjectId == objectId);
    }

    public async Task<IReadOnlyList<RoleAssignment>> GetOfSubjectAsync(string subjectId)
    {
        return await _context.RoleAssignments.Where(a => a.SubjectId == subjectId).ToListAsync();
    }

    public async Task<IReadOnlyList<RoleAssignment>> GetOnOrOfAsync(IReadOnlyCollection<string> entityTypes, string entityId, bool asSubjectToo)
    {
        var types = entityTypes.ToArray();
        return await _context.RoleAssignments
            .Where(a => (a.ObjectId == entityId && types.Contains(a.ObjectType)) || (asSubjectToo && a.SubjectId == entityId))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<RoleAssignment>> GetWithRolesAsync(IReadOnlyCollection<string> roleCodes)
    {
        var codes = roleCodes.ToArray();
        return await _context.RoleAssignments.Where(a => codes.Contains(a.RoleCode)).ToListAsync();
    }

    public async Task AddAsync(RoleAssignment assignment)
    {
        await _context.RoleAssignments.AddAsync(assignment);
    }

    public void Remove(RoleAssignment assignment)
    {
        _context.RoleAssignments.Remove(assignment);
    }
}
