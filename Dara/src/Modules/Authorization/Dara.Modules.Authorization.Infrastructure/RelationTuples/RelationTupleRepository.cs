using System.Linq.Expressions;
using Dara.Modules.Authorization.Application.Access.Schema;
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

    public async Task RemoveByObjectAsync(string objectType, string objectId)
    {
        // a set of the object is a subject too: group:g1#member
        var setPrefix = SubjectTypes.SetPrefix(objectType);
        Expression<Func<RelationTuple, bool>> isOfObject = t =>
            (t.ObjectType == objectType && t.ObjectId == objectId)
            || (t.SubjectId == objectId && (t.SubjectType == objectType || t.SubjectType.StartsWith(setPrefix)));

        // the local tuples are the loaded ones and those added in this save
        await _context.RelationTuples.Where(isOfObject).LoadAsync();
        _context.RelationTuples.RemoveRange(_context.RelationTuples.Local.Where(isOfObject.Compile()).ToList());
    }
}
