using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.GrantRelation;

internal class GrantRelationCommandHandler : ICommandHandler<GrantRelationCommand>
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
        var objectType = command.ObjectType.Value;
        var relation = command.Relation.Value;
        var subject = new SubjectReference(command.SubjectType.Type.Value, command.SubjectId, command.SubjectType.UsersetRelation?.Value);

        // what the graph refuses is refused for every object, so the access of the caller does not matter then
        var managesAccess = _graph.IsRelationAllowed(objectType, relation, subject.Type, subject.Relation)
            && _graph.FindGrantPermission(objectType, relation) is not null
            && await new AccessEvaluator(_graph, _tupleReader).ManagesAccessAsync(command.CallerId, objectType, command.ObjectId, relation);

        var tuple = await _tuples.FindAsync(objectType, command.ObjectId, relation, subject);
        if (tuple is null)
        {
            tuple = RelationTuple.Create(_graph, objectType, command.ObjectId, relation, subject);
            await _tuples.AddAsync(tuple);
        }

        tuple.Grant(_graph, managesAccess);
    }
}
