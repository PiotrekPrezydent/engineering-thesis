using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.UnitTests;

// the relation tuples of a test in memory
internal sealed class MemoryTuples : IRelationTupleReader
{
    private readonly List<(SubjectReference Object, string Relation, SubjectReference Subject)> _tuples = [];

    public int Queries { get; private set; }

    public MemoryTuples Add(SubjectReference obj, RelationName relation, SubjectReference subject)
    {
        _tuples.Add((obj, relation.Value, subject));
        return this;
    }

    public Task<ILookup<Guid, SubjectReference>> GetSubjectsAsync(string objectType, string relation, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default)
    {
        Queries++;
        return Task.FromResult(_tuples
            .Where(t => t.Object.Type == objectType && t.Relation == relation && objectIds.Contains(t.Object.Id))
            .ToLookup(t => t.Object.Id, t => t.Subject));
    }

    public Task<IReadOnlyList<Guid>> GetObjectIdsAsync(string objectType, CancellationToken cancellationToken = default)
    {
        Queries++;
        IReadOnlyList<Guid> ids = _tuples.Where(t => t.Object.Type == objectType).Select(t => t.Object.Id).Distinct().ToList();
        return Task.FromResult(ids);
    }
}
