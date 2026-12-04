using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Application.Access.IsAuthorized;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Application.Access.CheckAccess;

public class CheckAccessQueryHandler : IQueryHandler<CheckAccessQuery, AccessCheckDto>
{
    private readonly IReadModel _readModel;
    private readonly IRelationGraph _graph;
    private readonly IAuthorizationSchemaProvider _schema;

    public CheckAccessQueryHandler(IReadModel readModel, IRelationGraph graph, IAuthorizationSchemaProvider schema)
    {
        _readModel = readModel;
        _graph = graph;
        _schema = schema;
    }

    public async Task<AccessCheckDto> HandleAsync(CheckAccessQuery query)
    {
        var decision = await IsAuthorizedQueryHandler.CheckAsync(_readModel, _graph, _schema, query.SenderId, query.PermissionCode, query.ObjectId);
        return new AccessCheckDto(query.PermissionCode, query.ObjectId, decision.Allowed, decision.Via);
    }
}
