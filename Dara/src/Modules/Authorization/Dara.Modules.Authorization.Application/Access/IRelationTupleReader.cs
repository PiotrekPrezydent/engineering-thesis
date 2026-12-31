using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.Access;

// the stored relation tuples the evaluator walks
public interface IRelationTupleReader
{
    // the subjects of the tuples object#relation@subject by the id of the object, read for all the objects at once
    public Task<ILookup<Guid, SubjectReference>> GetSubjectsAsync(string objectType, string relation, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default);

    // every object of the type with at least one relation; the rights an object has over itself (Self) need no relation, so
    // an object with nothing but them is not here
    public Task<IReadOnlyList<Guid>> GetObjectIdsAsync(string objectType, CancellationToken cancellationToken = default);
}
