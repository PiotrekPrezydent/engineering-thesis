using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.Access.Schema;

namespace Dara.Modules.Authorization.Application.Access.Queries.LookupResources;

// checks every object that has a relation; the cost grows with the objects of the resource, but the number of queries
// does not
public class LookupResourcesQueryHandler : IQueryHandler<LookupResourcesQuery, IReadOnlyList<Guid>>
{
    private readonly AccessSchemaStore _schema;
    private readonly IRelationGraph _graph;

    public LookupResourcesQueryHandler(AccessSchemaStore schema, IRelationGraph graph)
    {
        _schema = schema;
        _graph = graph;
    }

    public async Task<IReadOnlyList<Guid>> HandleAsync(LookupResourcesQuery query)
    {
        var permission = new Permission(query.Permission);

        // a mistake in the code of the host, an empty list would hide it
        if (_schema.FindPermission(permission) is not { } declared || declared.Resource.Name != query.ResourceType)
            throw new InvalidOperationException($"No module declares permission {query.Permission} on {query.ResourceType}");

        var candidates = await _graph.GetObjectIdsAsync(declared.Resource);
        return await new AccessEvaluator(_schema, _graph).FilterAsync(query.CallerId, permission, candidates);
    }
}
