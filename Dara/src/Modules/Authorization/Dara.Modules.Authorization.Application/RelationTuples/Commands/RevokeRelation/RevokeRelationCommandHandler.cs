using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;

// on the same terms as a grant; the access of the caller is checked before the tuple is read, so a caller without it
// does not learn which relations exist
internal class RevokeRelationCommandHandler : ICommandHandler<RevokeRelationCommand>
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
        var obj = new ObjectReference(command.ObjectType.Value, command.ObjectId);
        var relation = command.Relation.Value;
        var subject = new SubjectReference(command.SubjectType.Type.Value, command.SubjectId, command.SubjectType.UsersetRelation?.Value);

        BusinessRules.Check(new RelationMustBeDeclaredRule(_graph, obj.Type, relation, subject));
        BusinessRules.Check(new RelationMustBeGrantableRule(_graph, obj.Type, relation));

        var managesAccess = await new AccessEvaluator(_graph, _tupleReader).ManagesAccessAsync(command.CallerId, obj, relation);
        BusinessRules.Check(new GranterMustManageAccessRule(managesAccess));

        var tuple = await _tuples.FindAsync(obj, relation, subject);
        BusinessRules.Check(new RelationMustBeEstablishedRule(tuple));

        tuple!.Revoke(_graph, managesAccess);
    }
}
