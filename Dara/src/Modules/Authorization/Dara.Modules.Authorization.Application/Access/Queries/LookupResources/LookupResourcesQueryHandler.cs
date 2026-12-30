using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Application.Access.Queries.LookupResources;

// checks every object of the type that has a relation, also of other accounts: the cost grows with all objects of the type
// in the database, only the number of queries does not. Good for thousands of objects; with many more, start from the
// relations of the caller instead
internal class LookupResourcesQueryHandler : IQueryHandler<LookupResourcesQuery, IReadOnlyList<Guid>>
{
    private readonly RelationGraph _graph;
    private readonly IRelationTupleReader _tuples;

    public LookupResourcesQueryHandler(RelationGraph graph, IRelationTupleReader tuples)
    {
        _graph = graph;
        _tuples = tuples;
    }

    public async Task<IReadOnlyList<Guid>> HandleAsync(LookupResourcesQuery query)
    {
        var resourceType = query.ResourceType.Value;
        var permission = query.Permission.Value;

        // a mistake in the code of the host, an empty list would hide it
        if (_graph.FindPermission(resourceType, permission) is null)
            throw new InvalidOperationException($"No module declares permission {permission} on {resourceType}");

        var candidates = await _tuples.GetObjectIdsAsync(resourceType);
        return await new AccessEvaluator(_graph, _tuples).FilterAsync(query.CallerId, resourceType, permission, candidates);
    }
}
