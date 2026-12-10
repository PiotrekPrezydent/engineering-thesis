using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.GrantRelation;

public class GrantRelationCommandHandler : ICommandHandler<GrantRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRelationTupleReader _tupleReader;
    private readonly RelationGraph _graph;

    public GrantRelationCommandHandler(IRelationTupleRepository tuples, IRelationTupleReader tupleReader, RelationGraph graph)
    {
        _tuples = tuples;
        _tupleReader = tupleReader;
        _graph = graph;
    }

    public async Task HandleAsync(GrantRelationCommand command)
    {
        var isDeclared = _graph.IsRelationAllowed(command.ObjectType, command.Relation, command.SubjectType, null);
        var isGrantable = _graph.FindGrantPermission(command.ObjectType, command.Relation) is not null;

        // what the graph refuses is refused for every object, so the access of the caller does not matter then
        var managesAccess = isDeclared && isGrantable && await new AccessEvaluator(_graph, _tupleReader).ManagesAccessAsync(
            command.CallerId, command.ObjectType, command.ObjectId, command.Relation);

        var tuple = RelationTuple.Grant(command.ObjectType, command.ObjectId.ToString(), command.Relation, command.SubjectType,
            command.SubjectId.ToString(), isDeclared, isGrantable, managesAccess);

        var existing = await _tuples.FindAsync(tuple.ObjectType, tuple.ObjectId, tuple.Relation, tuple.SubjectType, tuple.SubjectId);
        if (existing is null)
            await _tuples.AddAsync(tuple);
    }
}
