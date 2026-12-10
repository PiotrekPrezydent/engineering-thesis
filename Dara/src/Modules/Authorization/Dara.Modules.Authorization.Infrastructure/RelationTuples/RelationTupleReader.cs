using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

// one query per call, on the key of RelationTuples (object type, object id, relation), read only
public class RelationTupleReader : IRelationTupleReader
{
    private readonly AuthorizationContext _context;

    public RelationTupleReader(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<ILookup<Guid, SubjectReference>> GetSubjectsAsync(string objectType, string relation, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default)
    {
        var ids = objectIds.Select(id => id.ToString()).ToList();
        var tuples = await _context.RelationTuples.AsNoTracking()
            .Where(t => t.ObjectType == objectType && ids.Contains(t.ObjectId) && t.Relation == relation)
            .Select(t => new { t.ObjectId, t.SubjectType, t.SubjectId })
            .ToListAsync(cancellationToken);

        return tuples.ToLookup(t => Guid.Parse(t.ObjectId), t => ToSubject(t.SubjectType, t.SubjectId));
    }

    public async Task<IReadOnlyList<Guid>> GetObjectIdsAsync(string objectType, CancellationToken cancellationToken = default)
    {
        var ids = await _context.RelationTuples.AsNoTracking()
            .Where(t => t.ObjectType == objectType)
            .Select(t => t.ObjectId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.Select(Guid.Parse).ToList();
    }

    // a set of subjects is stored as group#member
    private static SubjectReference ToSubject(string subjectType, string subjectId)
    {
        var parts = subjectType.Split('#', 2);
        return new SubjectReference(parts[0], Guid.Parse(subjectId), parts.ElementAtOrDefault(1));
    }
}
