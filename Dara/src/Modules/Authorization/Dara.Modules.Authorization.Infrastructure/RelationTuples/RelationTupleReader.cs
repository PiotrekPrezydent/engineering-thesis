using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

// one query per call, on the unique index of RelationTuples (object type, object id, relation), read only
internal class RelationTupleReader : IRelationTupleReader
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
            .Where(t => t.ObjectType == objectType && ids.Contains(t.ObjectId) && t.Relation == relation && t.IsActive)
            .Select(t => new { t.ObjectId, t.SubjectType, t.SubjectId, t.SubjectRelation })
            .ToListAsync(cancellationToken);

        return tuples.ToLookup(t => Guid.Parse(t.ObjectId), t => new SubjectReference(t.SubjectType, Guid.Parse(t.SubjectId), t.SubjectRelation));
    }

    public async Task<IReadOnlyList<Guid>> GetObjectIdsAsync(string objectType, CancellationToken cancellationToken = default)
    {
        var ids = await _context.RelationTuples.AsNoTracking()
            .Where(t => t.ObjectType == objectType && t.IsActive)
            .Select(t => t.ObjectId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.Select(Guid.Parse).ToList();
    }
}
