using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access.Schema;

namespace Dara.Modules.Authorization.Application.Access;

// the stored relation tuples as a graph the evaluator walks
public interface IRelationGraph
{
    // the subjects of the tuples object#relation@subject by the id of the object, read for all the objects at once
    public Task<ILookup<Guid, RelationSubject>> GetSubjectsAsync(Resource resource, Relation relation, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default);

    // every object of the resource with at least one relation; one without any has nobody who could reach it
    public Task<IReadOnlyList<Guid>> GetObjectIdsAsync(Resource resource, CancellationToken cancellationToken = default);
}

// one object, or with a relation everybody in it: group:{id}#member
public sealed record RelationSubject(ResourceRef Object, Relation? Relation = null)
{
    public string Type => SubjectTypes.Of(Object.Resource, Relation);

    public override string ToString() => Relation is null ? Object.ToString() : $"{Object}#{Relation.Name}";
}
