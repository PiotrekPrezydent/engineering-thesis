using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Application.Access.Schema;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;

public class CheckPermissionQueryHandler : IQueryHandler<CheckPermissionQuery, bool>
{
    private readonly AccessSchemaStore _schema;
    private readonly IRelationGraph _graph;
    private readonly ILogger<CheckPermissionQueryHandler> _logger;

    public CheckPermissionQueryHandler(AccessSchemaStore schema, IRelationGraph graph, ILogger<CheckPermissionQueryHandler> logger)
    {
        _schema = schema;
        _graph = graph;
        _logger = logger;
    }

    public async Task<bool> HandleAsync(CheckPermissionQuery query)
    {
        var permission = new Permission(query.Permission);

        // a mistake in the code of the host, a denial would hide it
        if (_schema.FindPermission(permission) is null)
            throw new InvalidOperationException($"No module declares permission {query.Permission}");

        var decision = await new AccessEvaluator(_schema, _graph).CheckAsync(query.CallerId, permission, query.ObjectId);
        _logger.LogDebug("{Permission} ON {ObjectId} FOR {CallerId}: {Via}", query.Permission, query.ObjectId, query.CallerId, decision.Via ?? "denied");
        return decision.Allowed;
    }
}
