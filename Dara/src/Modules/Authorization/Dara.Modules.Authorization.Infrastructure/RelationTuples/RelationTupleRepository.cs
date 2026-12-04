using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

public class RelationTupleRepository : IRelationTupleRepository
{
    private readonly AuthorizationContext _context;

    public RelationTupleRepository(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<RelationTuple?> FindAsync(string objectType, string objectId, string relation, string subjectType, string subjectId)
    {
        return await _context.RelationTuples.FirstOrDefaultAsync(t => t.ObjectType == objectType && t.ObjectId == objectId
            && t.Relation == relation && t.SubjectType == subjectType && t.SubjectId == subjectId);
    }

    public async Task<IReadOnlyList<RelationTuple>> GetOfEntityAsync(IReadOnlyCollection<string> entityTypes, string entityId)
    {
        var types = entityTypes.ToArray();
        return await _context.RelationTuples
            .Where(t => (t.ObjectId == entityId && types.Contains(t.ObjectType)) || (t.SubjectId == entityId && types.Contains(t.SubjectType)))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<RelationTuple>> GetOfRelationsAsync(IReadOnlyCollection<string> relationKeys)
    {
        var keys = relationKeys.ToArray();
        return await _context.RelationTuples.Where(t => keys.Contains(t.ObjectType + "#" + t.Relation)).ToListAsync();
    }

    public async Task AddAsync(RelationTuple tuple)
    {
        await _context.RelationTuples.AddAsync(tuple);
    }

    public void Remove(RelationTuple tuple)
    {
        _context.RelationTuples.Remove(tuple);
    }
}
