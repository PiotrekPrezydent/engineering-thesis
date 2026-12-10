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

    public async Task<RelationTuple?> FindAsync(string objectType, Guid objectId, string relation, SubjectReference subject)
    {
        var objectKey = objectId.ToString();
        var subjectKey = subject.Id.ToString();
        return await _context.RelationTuples.SingleOrDefaultAsync(t =>
            t.ObjectType == objectType && t.ObjectId == objectKey && t.Relation == relation
            && t.SubjectType == subject.Type && t.SubjectId == subjectKey && t.SubjectRelation == subject.Relation);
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
