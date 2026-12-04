using Dara.Modules.Authorization.Domain.Access;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

// one query per step of an access path, on the key of RelationTuples (object type, object id, relation), read only
public class RelationGraph : IRelationGraph
{
    private readonly AuthorizationContext _context;

    public RelationGraph(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyCollection<string>> GetSubjectIdsAsync(string objectType, IReadOnlyCollection<string> objectIds, string relation,
        CancellationToken cancellationToken = default)
    {
        var ids = objectIds.ToArray();
        return await _context.RelationTuples.AsNoTracking()
            .Where(t => t.ObjectType == objectType && t.Relation == relation && ids.Contains(t.ObjectId))
            .Select(t => t.SubjectId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasSubjectAsync(string objectType, IReadOnlyCollection<string> objectIds, string relation,
        IReadOnlyCollection<string> subjectIds, CancellationToken cancellationToken = default)
    {
        var ids = objectIds.ToArray();
        var subjects = subjectIds.ToArray();
        return await _context.RelationTuples.AsNoTracking()
            .AnyAsync(t => t.ObjectType == objectType && t.Relation == relation && ids.Contains(t.ObjectId) && subjects.Contains(t.SubjectId),
                cancellationToken);
    }
}
