using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Application.Access.IsAuthorized;

// default deny: an additional role of the sender or an access path of the schema allows (AccessEvaluator)
public class IsAuthorizedQueryHandler : IQueryHandler<IsAuthorizedQuery, bool>
{
    private readonly IReadModel _readModel;
    private readonly IRelationGraph _graph;
    private readonly IAuthorizationSchemaProvider _schema;

    public IsAuthorizedQueryHandler(IReadModel readModel, IRelationGraph graph, IAuthorizationSchemaProvider schema)
    {
        _readModel = readModel;
        _graph = graph;
        _schema = schema;
    }

    public async Task<bool> HandleAsync(IsAuthorizedQuery query)
    {
        var decision = await CheckAsync(_readModel, _graph, _schema, query.SenderId, query.PermissionCode, query.ObjectId);
        return decision.Allowed;
    }

    internal static async Task<AccessDecision> CheckAsync(IReadModel readModel, IRelationGraph graph, IAuthorizationSchemaProvider schema,
        Guid senderId, string permissionCode, string objectId)
    {
        var subjectId = senderId.ToString("D");
        var assignments = await readModel.Query<RoleAssignment>().Where(a => a.SubjectId == subjectId).ToListAsync();
        var caller = Callers.Of(senderId, assignments);
        return await new AccessEvaluator(schema.Current, graph).CheckPermissionAsync(caller, permissionCode, objectId);
    }
}
