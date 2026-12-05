using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Application.RelationTuples.RevokeRelation;

// on the same terms as a grant
public class RevokeRelationCommandHandler : ICommandHandler<RevokeRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRelationGraph _graph;
    private readonly IAccessSchemaProvider _schema;

    public RevokeRelationCommandHandler(IRelationTupleRepository tuples, IRelationGraph graph, IAccessSchemaProvider schema)
    {
        _tuples = tuples;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(RevokeRelationCommand command)
    {
        var schema = _schema.Current;
        Check(new RelationMustBeDeclaredRule(schema.FindRelation(command.ObjectType, command.Relation), command.ObjectType, command.Relation,
            command.SubjectType));
        var tuple = await _tuples.FindAsync(command.ObjectType, command.ObjectId, command.Relation, command.SubjectType, command.SubjectId);
        Check(new RelationMustBeEstablishedRule(tuple));

        var granter = await Granters.ReadAsync(new AccessEvaluator(schema, _graph), EntityIds.Of(command.SenderId), command.ObjectType, command.ObjectId);
        tuple!.Revoke(schema, granter);
        _tuples.Remove(tuple);
    }

    private static void Check(IBuisnessRule rule)
    {
        if (rule.IsBroken())
            throw new BuisnessRuleValidationException(rule);
    }
}