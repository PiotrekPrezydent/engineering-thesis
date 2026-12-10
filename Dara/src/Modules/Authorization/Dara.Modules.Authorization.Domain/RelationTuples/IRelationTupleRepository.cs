namespace Dara.Modules.Authorization.Domain.RelationTuples;

public interface IRelationTupleRepository : IRepository
{
    public Task<RelationTuple?> FindAsync(string objectType, Guid objectId, string relation, SubjectReference subject);

    public Task AddAsync(RelationTuple tuple);

    public void Remove(RelationTuple tuple);
}
