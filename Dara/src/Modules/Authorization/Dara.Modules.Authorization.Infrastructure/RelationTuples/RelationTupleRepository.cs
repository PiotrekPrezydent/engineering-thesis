using System.Linq.Expressions;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

internal class RelationTupleRepository : IRelationTupleRepository
{
    private readonly AuthorizationContext _context;

    public RelationTupleRepository(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<RelationTuple?> FindAsync(ObjectReference obj, string relation, SubjectReference subject)
    {
        var objectId = obj.Id.ToString();
        var subjectId = subject.Id.ToString();
        var tuples = await GetCurrentAsync(t =>
            t.ObjectType == obj.Type && t.ObjectId == objectId && t.Relation == relation
            && t.SubjectType == subject.Type && t.SubjectId == subjectId && t.SubjectRelation == subject.Relation);
        return tuples.SingleOrDefault();
    }

    public async Task AddAsync(RelationTuple tuple)
    {
        await _context.RelationTuples.AddAsync(tuple);
    }

    public async Task RemoveObjectAsync(ObjectReference obj)
    {
        if (!await IsObjectRemovedAsync(obj))
            await _context.RemovedObjects.AddAsync(new RemovedObject(obj.Type, obj.Id.ToString()));

        var id = obj.Id.ToString();
        var tuples = await GetCurrentAsync(t =>
            (t.ObjectType == obj.Type && t.ObjectId == id) || (t.SubjectType == obj.Type && t.SubjectId == id));
        _context.RelationTuples.RemoveRange(tuples);
    }

    public async Task<bool> IsObjectRemovedAsync(ObjectReference obj)
    {
        return await _context.RemovedObjects.FindAsync(obj.Type, obj.Id.ToString()) is not null;
    }

    // several changes may share one save: the local tuples have the ones added in it and not the ones removed in it
    private async Task<List<RelationTuple>> GetCurrentAsync(Expression<Func<RelationTuple, bool>> condition)
    {
        await _context.RelationTuples.Where(condition).LoadAsync();
        return _context.RelationTuples.Local.Where(condition.Compile()).ToList();
    }
}
