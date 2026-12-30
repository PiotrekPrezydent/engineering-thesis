using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;

internal class CheckPermissionQueryHandler : IQueryHandler<CheckPermissionQuery, bool>
{
    private readonly RelationGraph _graph;
    private readonly IRelationTupleReader _tuples;
    private readonly ILogger<CheckPermissionQueryHandler> _logger;

    public CheckPermissionQueryHandler(RelationGraph graph, IRelationTupleReader tuples, ILogger<CheckPermissionQueryHandler> logger)
    {
        _graph = graph;
        _tuples = tuples;
        _logger = logger;
    }

    public async Task<bool> HandleAsync(CheckPermissionQuery query)
    {
        var resourceType = query.ResourceType.Value;
        var permission = query.Permission.Value;

        // a mistake in the code of the host, a denial would hide it
        if (_graph.FindPermission(resourceType, permission) is null)
            throw new InvalidOperationException($"No module declares permission {permission} on {resourceType}");

        var decision = await new AccessEvaluator(_graph, _tuples).CheckAsync(query.CallerId, permission, new ObjectReference(resourceType, query.ObjectId));
        _logger.LogDebug("{Permission} ON {ResourceType}:{ObjectId} FOR {CallerId}: {Via}",
            permission, resourceType, query.ObjectId, query.CallerId, decision.Via ?? "denied");
        return decision.Allowed;
    }
}
