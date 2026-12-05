using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RelationTuples;

public interface IRelationTupleRepository : IRepository
{
    public Task<RelationTuple?> FindAsync(string objectType, string objectId, string relation, string subjectType, string subjectId);

    // the tuples with the entity as the object or as the subject
    public Task<IReadOnlyList<RelationTuple>> GetOfEntityAsync(string entityType, string entityId);

    public Task AddAsync(RelationTuple tuple);

    public void Remove(RelationTuple tuple);
}
