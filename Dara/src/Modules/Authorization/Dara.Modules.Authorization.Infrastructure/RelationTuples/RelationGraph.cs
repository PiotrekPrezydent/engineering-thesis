using Dara.Modules.Authorization.Domain.Access;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

// one query per relation of an object, on the key of RelationTuples (object type, object id, relation), read only
public class RelationGraph : IRelationGraph
{
    private readonly AuthorizationContext _context;

    public RelationGraph(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<string>> GetSubjectIdsAsync(string objectType, string objectId, string relation, string subjectType,
        CancellationToken cancellationToken = default)
    {
        return await _context.RelationTuples.AsNoTracking()
            .Where(t => t.ObjectType == objectType && t.ObjectId == objectId && t.Relation == relation && t.SubjectType == subjectType)
            .Select(t => t.SubjectId)
            .ToListAsync(cancellationToken);
    }
}