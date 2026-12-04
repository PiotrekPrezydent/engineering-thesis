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

namespace Dara.Modules.Authorization.Application.RelationTuples.GrantRelation;

// the granter manages access to the entity and every role the relation gives there, by a relation or an additional
// role (AccessEvaluator), or is the administrator of the server
public class GrantRelationCommandHandler : ICommandHandler<GrantRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRoleAssignmentRepository _assignments;
    private readonly IRelationGraph _graph;
    private readonly IAuthorizationSchemaProvider _schema;

    public GrantRelationCommandHandler(IRelationTupleRepository tuples, IRoleAssignmentRepository assignments, IRelationGraph graph,
        IAuthorizationSchemaProvider schema)
    {
        _tuples = tuples;
        _assignments = assignments;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(GrantRelationCommand command)
    {
        var schema = _schema.Current;
        var declared = schema.FindRelation(command.ObjectType, command.Relation);
        Check(new RelationMustBeDeclaredRule(declared, command.ObjectType, command.Relation, command.SubjectType));

        var caller = Callers.Of(command.SenderId, await _assignments.GetOfSubjectAsync(EntityIds.Of(command.SenderId)));
        var granter = await Callers.ReadGranterAsync(new AccessEvaluator(schema, _graph), schema, caller, command.ObjectType,
            declared!.ObjectRoleCodes, command.ObjectId);
        var existing = await _tuples.FindAsync(command.ObjectType, command.ObjectId, command.Relation, command.SubjectType, command.SubjectId);

        await _tuples.AddAsync(RelationTuple.Grant(schema, command.ObjectType, command.ObjectId, command.Relation, command.SubjectType,
            command.SubjectId, granter, existing is not null));
    }

    private static void Check(IBuisnessRule rule)
    {
        if (rule.IsBroken())
            throw new BuisnessRuleValidationException(rule);
    }
}
