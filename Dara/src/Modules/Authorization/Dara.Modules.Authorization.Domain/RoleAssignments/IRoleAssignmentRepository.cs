using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments;

public interface IRoleAssignmentRepository : IRepository
{
    public Task<RoleAssignment?> FindAsync(string subjectId, string roleCode, string objectId);

    // every additional role of the client
    public Task<IReadOnlyList<RoleAssignment>> GetOfSubjectAsync(string subjectId);

    // the additional roles on an entity of one id and one of the types, and, when the entity is a caller, those it holds
    public Task<IReadOnlyList<RoleAssignment>> GetOnOrOfAsync(IReadOnlyCollection<string> entityTypes, string entityId, bool asSubjectToo);

    public Task<IReadOnlyList<RoleAssignment>> GetWithRolesAsync(IReadOnlyCollection<string> roleCodes);

    public Task AddAsync(RoleAssignment assignment);

    public void Remove(RoleAssignment assignment);
}
