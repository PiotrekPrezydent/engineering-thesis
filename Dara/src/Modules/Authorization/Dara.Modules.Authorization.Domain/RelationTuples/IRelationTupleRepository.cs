namespace Dara.Modules.Authorization.Domain.RelationTuples;

// sees its own changes before they are saved, because one command may add and remove the same tuple
public interface IRelationTupleRepository : IRepository
{
    public Task<RelationTuple?> FindAsync(string objectType, string objectId, string relation, string subjectType, string subjectId);

    public Task AddAsync(RelationTuple tuple);

    public void Remove(RelationTuple tuple);

    // the tuples in which the entity is the object or the subject
    public Task RemoveByObjectAsync(string objectType, string objectId);
}
