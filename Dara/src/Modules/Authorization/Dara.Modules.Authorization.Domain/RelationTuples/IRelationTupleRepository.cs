using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RelationTuples;

public interface IRelationTupleRepository : IRepository
{
    public Task<RelationTuple?> FindAsync(string objectType, string objectId, string relation, string subjectType, string subjectId);

    // the tuples with an entity of one id and one of the types as the object or as the subject
    public Task<IReadOnlyList<RelationTuple>> GetOfEntityAsync(IReadOnlyCollection<string> entityTypes, string entityId);

    // the tuples of relations ("<object type>#<name>") the schema no longer declares
    public Task<IReadOnlyList<RelationTuple>> GetOfRelationsAsync(IReadOnlyCollection<string> relationKeys);

    public Task AddAsync(RelationTuple tuple);

    public void Remove(RelationTuple tuple);
}
