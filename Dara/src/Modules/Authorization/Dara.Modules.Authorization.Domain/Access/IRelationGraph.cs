namespace Dara.Modules.Authorization.Domain.Access;

// the stored relation tuples as a graph the evaluator walks, one query per relation of an object
public interface IRelationGraph
{
    // the subjects of the tuples object#relation@subject of one object whose subject is of the given type
    public Task<IReadOnlyList<string>> GetSubjectIdsAsync(string objectType, string objectId, string relation, string subjectType,
        CancellationToken cancellationToken = default);
}
