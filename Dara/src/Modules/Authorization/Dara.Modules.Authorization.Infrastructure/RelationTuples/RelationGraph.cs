using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

// one query per call, on the key of RelationTuples (object type, object id, relation), read only
public class RelationGraph : IRelationGraph
{
    private readonly AuthorizationContext _context;

    public RelationGraph(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<ILookup<Guid, RelationSubject>> GetSubjectsAsync(Resource resource, Relation relation, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default)
    {
        var ids = objectIds.Select(id => id.ToString()).ToList();
        var tuples = await _context.RelationTuples.AsNoTracking()
            .Where(t => t.ObjectType == resource.Name && ids.Contains(t.ObjectId) && t.Relation == relation.Name)
            .Select(t => new { t.ObjectId, t.SubjectType, t.SubjectId })
            .ToListAsync(cancellationToken);

        return tuples.ToLookup(t => Guid.Parse(t.ObjectId), t => ToSubject(t.SubjectType, t.SubjectId));
    }

    public async Task<IReadOnlyList<Guid>> GetObjectIdsAsync(Resource resource, CancellationToken cancellationToken = default)
    {
        var ids = await _context.RelationTuples.AsNoTracking()
            .Where(t => t.ObjectType == resource.Name)
            .Select(t => t.ObjectId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.Select(Guid.Parse).ToList();
    }

    private static RelationSubject ToSubject(string subjectType, string subjectId)
    {
        var (resource, relation) = SubjectTypes.Parse(subjectType);
        return new RelationSubject(resource.Ref(Guid.Parse(subjectId)), relation);
    }
}
