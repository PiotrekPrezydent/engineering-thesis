using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.Schema.Rules;

namespace Dara.Modules.Authorization.Application.RoleAssignments.GrantRole;

// the granter manages access to the entity and holds a role there that manages the role, by a relation or an
// additional role (AccessEvaluator), or is the administrator of the server
public class GrantRoleCommandHandler : ICommandHandler<GrantRoleCommand>
{
    private readonly IRoleAssignmentRepository _assignments;
    private readonly IRoleAssignmentChecker _checker;
    private readonly IRelationGraph _graph;
    private readonly IAuthorizationSchemaProvider _schema;

    public GrantRoleCommandHandler(IRoleAssignmentRepository assignments, IRoleAssignmentChecker checker, IRelationGraph graph,
        IAuthorizationSchemaProvider schema)
    {
        _assignments = assignments;
        _checker = checker;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(GrantRoleCommand command)
    {
        var schema = _schema.Current;
        var role = schema.FindRole(command.RoleCode);
        var rule = new RoleMustExistRule(role);
        if (rule.IsBroken())
            throw new BuisnessRuleValidationException(rule);

        var caller = Callers.Of(command.SenderId, await _assignments.GetOfSubjectAsync(EntityIds.Of(command.SenderId)));
        var granter = await Callers.ReadGranterAsync(new AccessEvaluator(schema, _graph), schema, caller, role!, command.ObjectId);

        await _assignments.AddAsync(RoleAssignment.Grant(EntityIds.Of(command.SubjectId), role!, command.ObjectId, granter, _checker));
    }
}
