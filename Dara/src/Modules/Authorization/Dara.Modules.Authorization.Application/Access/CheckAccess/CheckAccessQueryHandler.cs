using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Application.Access.CheckAccess;

public class CheckAccessQueryHandler : IQueryHandler<CheckAccessQuery, AccessCheckDto>
{
    private readonly IRelationGraph _graph;
    private readonly IAccessSchemaProvider _schema;

    public CheckAccessQueryHandler(IRelationGraph graph, IAccessSchemaProvider schema)
    {
        _graph = graph;
        _schema = schema;
    }

    public async Task<AccessCheckDto> HandleAsync(CheckAccessQuery query)
    {
        var decision = await new AccessEvaluator(_schema.Current, _graph).CheckAsync(EntityIds.Of(query.SenderId), query.PermissionCode, query.ObjectId);
        return new AccessCheckDto(query.PermissionCode, query.ObjectId, decision.Allowed, decision.Via);
    }
}