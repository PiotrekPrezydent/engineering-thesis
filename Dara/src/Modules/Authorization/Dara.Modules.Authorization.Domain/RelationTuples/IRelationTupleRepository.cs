namespace Dara.Modules.Authorization.Domain.RelationTuples;

public interface IRelationTupleRepository : IRepository
{
    // also an inactive one
    public Task<RelationTuple?> FindAsync(ObjectReference obj, string relation, SubjectReference subject);

    public Task AddAsync(RelationTuple tuple);

    // deletes every tuple in which it is the object or the subject, also the ones granted through the api, and remembers it
    public Task RemoveObjectAsync(ObjectReference obj);

    public Task<bool> IsObjectRemovedAsync(ObjectReference obj);
}
