using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Application.Access.Queries.LookupResources;

// checks every object that has a relation; the cost grows with the objects of the resource, but the number of queries
// does not
public class LookupResourcesQueryHandler : IQueryHandler<LookupResourcesQuery, IReadOnlyList<Guid>>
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
