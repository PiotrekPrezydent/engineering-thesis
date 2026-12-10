using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

public class RelationTupleRepository : IRelationTupleRepository
{
    private readonly AuthorizationContext _context;

    public RelationTupleRepository(AuthorizationContext context)
    {
        _context = context;
    }

    // unlike a query, find returns a tuple added in this save; a removed one stays tracked until the save
    public async Task<RelationTuple?> FindAsync(string objectType, string objectId, string relation, string subjectType, string subjectId)
    {
        var tuple = await _context.RelationTuples.FindAsync(objectType, objectId, relation, subjectType, subjectId);
        return tuple is null || _context.Entry(tuple).State == EntityState.Deleted ? null : tuple;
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
