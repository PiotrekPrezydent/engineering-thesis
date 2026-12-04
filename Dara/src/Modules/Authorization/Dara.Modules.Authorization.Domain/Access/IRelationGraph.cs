namespace Dara.Modules.Authorization.Domain.Access;

// the stored relation tuples as a graph the evaluator walks, one query per step of an access path
public interface IRelationGraph
{
    // the subjects of the tuples object#relation@subject of the given objects of one type ("*" included as it is)
    public Task<IReadOnlyCollection<string>> GetSubjectIdsAsync(string objectType, IReadOnlyCollection<string> objectIds, string relation,
        CancellationToken cancellationToken = default);

    // whether a tuple of one of the objects names one of the subjects
    public Task<bool> HasSubjectAsync(string objectType, IReadOnlyCollection<string> objectIds, string relation,
        IReadOnlyCollection<string> subjectIds, CancellationToken cancellationToken = default);
}
