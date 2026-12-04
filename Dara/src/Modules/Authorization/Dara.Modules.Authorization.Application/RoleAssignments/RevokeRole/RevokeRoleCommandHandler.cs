using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.RoleAssignments.Rules;
using Dara.Modules.Authorization.Domain.Schema.Rules;

namespace Dara.Modules.Authorization.Application.RoleAssignments.RevokeRole;

public class RevokeRoleCommandHandler : ICommandHandler<RevokeRoleCommand>
{
    private readonly IRoleAssignmentRepository _assignments;
    private readonly IRelationGraph _graph;
    private readonly IAuthorizationSchemaProvider _schema;

    public RevokeRoleCommandHandler(IRoleAssignmentRepository assignments, IRelationGraph graph, IAuthorizationSchemaProvider schema)
    {
        _assignments = assignments;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(RevokeRoleCommand command)
    {
        var schema = _schema.Current;
        var role = schema.FindRole(command.RoleCode);
        Check(new RoleMustExistRule(role));

        var assignment = await _assignments.FindAsync(EntityIds.Of(command.SubjectId), command.RoleCode, command.ObjectId);
        Check(new RoleMustBeAssignedRule(assignment));

        var caller = Callers.Of(command.SenderId, await _assignments.GetOfSubjectAsync(EntityIds.Of(command.SenderId)));
        var granter = await Callers.ReadGranterAsync(new AccessEvaluator(schema, _graph), schema, caller, role!, command.ObjectId);
        assignment!.Revoke(granter);
        _assignments.Remove(assignment);
    }

    private static void Check(IBuisnessRule rule)
    {
        if (rule.IsBroken())
            throw new BuisnessRuleValidationException(rule);
    }
}
