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

    public async Task<RelationTuple?> FindAsync(string objectType, Guid objectId, string relation, SubjectReference subject)
    {
        var objectKey = objectId.ToString();
        var subjectKey = subject.Id.ToString();
        var tuples = await GetCurrentAsync(t =>
            t.ObjectType == objectType && t.ObjectId == objectKey && t.Relation == relation
            && t.SubjectType == subject.Type && t.SubjectId == subjectKey && t.SubjectRelation == subject.Relation);
        return tuples.SingleOrDefault();
    }

    public async Task AddAsync(RelationTuple tuple)
    {
        await _context.RelationTuples.AddAsync(tuple);
    }

    public async Task RemoveObjectAsync(string objectType, Guid objectId)
    {
        if (!await IsObjectRemovedAsync(objectType, objectId))
            await _context.RemovedObjects.AddAsync(new RemovedObject(objectType, objectId));

        var key = objectId.ToString();
        var tuples = await GetCurrentAsync(t =>
            (t.ObjectType == objectType && t.ObjectId == key) || (t.SubjectType == objectType && t.SubjectId == key));
        _context.RelationTuples.RemoveRange(tuples);
    }

    public async Task<bool> IsObjectRemovedAsync(string objectType, Guid objectId)
    {
        return await _context.RemovedObjects.FindAsync(objectType, objectId.ToString()) is not null;
    }

    // several changes may share one save: the local tuples have the ones added in it and not the ones removed in it
    private async Task<List<RelationTuple>> GetCurrentAsync(Expression<Func<RelationTuple, bool>> condition)
    {
        await _context.RelationTuples.Where(condition).LoadAsync();
        return _context.RelationTuples.Local.Where(condition.Compile()).ToList();
    }
}
