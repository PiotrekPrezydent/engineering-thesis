namespace Dara.Modules.Authorization.Domain.RelationTuples;

public interface IRelationTupleRepository : IRepository
{
    public Task<RelationTuple?> FindAsync(string objectType, Guid objectId, string relation, SubjectReference subject);

    public Task AddAsync(RelationTuple tuple);

    public void Remove(RelationTuple tuple);

    // every tuple in which it is the object or the subject, also the ones granted through the api
    public Task RemoveByObjectAsync(string objectType, Guid objectId);
}
