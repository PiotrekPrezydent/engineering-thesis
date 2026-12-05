using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Application.Access.IsAuthorized;

// default deny: the evaluator walks the relations from the object to the caller
public class IsAuthorizedQueryHandler : IQueryHandler<IsAuthorizedQuery, bool>
{
    private readonly IRelationGraph _graph;
    private readonly IAccessSchemaProvider _schema;

    public IsAuthorizedQueryHandler(IRelationGraph graph, IAccessSchemaProvider schema)
    {
        _graph = graph;
        _schema = schema;
    }

    public async Task<bool> HandleAsync(IsAuthorizedQuery query)
    {
        var decision = await new AccessEvaluator(_schema.Current, _graph).CheckAsync(EntityIds.Of(query.SenderId), query.PermissionCode, query.ObjectId);
        return decision.Allowed;
    }
}