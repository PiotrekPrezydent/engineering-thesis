using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;

// on the same terms as a grant; the access of the caller is checked before the tuple is read, so a caller without it
// does not learn which relations exist
public class RevokeRelationCommandHandler : ICommandHandler<RevokeRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRelationGraph _graph;
    private readonly AccessSchemaStore _schema;

    public RevokeRelationCommandHandler(IRelationTupleRepository tuples, IRelationGraph graph, AccessSchemaStore schema)
    {
        _tuples = tuples;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(RevokeRelationCommand command)
    {
        var isDeclared = _schema.IsRelationDeclared(command.ObjectType, command.Relation, command.SubjectType);
        Check(new RelationMustBeDeclaredRule(isDeclared, command.ObjectType, command.Relation, command.SubjectType));

        var isGrantable = _schema.FindGrantPermission(command.ObjectType, command.Relation) is not null;
        Check(new RelationMustBeGrantableRule(isGrantable, command.ObjectType, command.Relation));

        var managesAccess = await new AccessEvaluator(_schema, _graph).ManagesAccessAsync(
            command.CallerId, new Resource(command.ObjectType).Ref(command.ObjectId), new Relation(command.Relation));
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
