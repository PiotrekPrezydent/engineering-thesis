using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Dara.Modules.Authorization.Domain.RoleAssignments;

namespace Dara.Modules.Authorization.Application.RelationTuples.RevokeRelation;

// on the same terms as a grant; a tuple a module published in a managed relation (the creator as the owner) can be
// revoked too, the module does not publish it again until its state changes
public class RevokeRelationCommandHandler : ICommandHandler<RevokeRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRoleAssignmentRepository _assignments;
    private readonly IRelationGraph _graph;
    private readonly IAuthorizationSchemaProvider _schema;

    public RevokeRelationCommandHandler(IRelationTupleRepository tuples, IRoleAssignmentRepository assignments, IRelationGraph graph,
        IAuthorizationSchemaProvider schema)
    {
        _tuples = tuples;
        _assignments = assignments;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(RevokeRelationCommand command)
    {
        var schema = _schema.Current;
        var declared = schema.FindRelation(command.ObjectType, command.Relation);
        Check(new RelationMustBeDeclaredRule(declared, command.ObjectType, command.Relation, command.SubjectType));
        var tuple = await _tuples.FindAsync(command.ObjectType, command.ObjectId, command.Relation, command.SubjectType, command.SubjectId);
        Check(new RelationMustBeEstablishedRule(tuple));

        var caller = Callers.Of(command.SenderId, await _assignments.GetOfSubjectAsync(EntityIds.Of(command.SenderId)));
        var granter = await Callers.ReadGranterAsync(new AccessEvaluator(schema, _graph), schema, caller, command.ObjectType,
            declared!.ObjectRoleCodes, command.ObjectId);
        tuple!.Revoke(schema, granter);
        _tuples.Remove(tuple);
    }

    private static void Check(IBuisnessRule rule)
    {
        if (rule.IsBroken())
            throw new BuisnessRuleValidationException(rule);
    }
}
