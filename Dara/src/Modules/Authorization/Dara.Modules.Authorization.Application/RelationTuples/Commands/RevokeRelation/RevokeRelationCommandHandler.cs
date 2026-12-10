using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;

// on the same terms as a grant; the access of the caller is checked before the tuple is read, so a caller without it
// does not learn which relations exist
public class RevokeRelationCommandHandler : ICommandHandler<RevokeRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRelationTupleReader _tupleReader;
    private readonly RelationGraph _graph;

    public RevokeRelationCommandHandler(IRelationTupleRepository tuples, IRelationTupleReader tupleReader, RelationGraph graph)
    {
        _tuples = tuples;
        _tupleReader = tupleReader;
        _graph = graph;
    }

    public async Task HandleAsync(RevokeRelationCommand command)
    {
        var isDeclared = _graph.IsRelationAllowed(command.ObjectType, command.Relation, command.SubjectType, null);
        Check(new RelationMustBeDeclaredRule(isDeclared, command.ObjectType, command.Relation, command.SubjectType));

        var isGrantable = _graph.FindGrantPermission(command.ObjectType, command.Relation) is not null;
        Check(new RelationMustBeGrantableRule(isGrantable, command.ObjectType, command.Relation));

        var managesAccess = await new AccessEvaluator(_graph, _tupleReader).ManagesAccessAsync(
            command.CallerId, command.ObjectType, command.ObjectId, command.Relation);
        Check(new GranterMustManageAccessRule(managesAccess));

        var tuple = await _tuples.FindAsync(command.ObjectType, command.ObjectId.ToString(), command.Relation, command.SubjectType,
            command.SubjectId.ToString());
        Check(new RelationMustBeEstablishedRule(tuple));

        tuple!.Revoke(isGrantable, managesAccess);
        _tuples.Remove(tuple);
    }

    private static void Check(IBusinessRule rule)
    {
        if (rule.IsBroken())
            throw new BusinessRuleValidationException(rule);
    }
}
