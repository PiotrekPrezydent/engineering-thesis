using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.GrantRelation;

// the granter holds manage_access on the object, or administers the server
public class GrantRelationCommandHandler : ICommandHandler<GrantRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRelationGraph _graph;
    private readonly IAccessSchemaProvider _schema;

    public GrantRelationCommandHandler(IRelationTupleRepository tuples, IRelationGraph graph, IAccessSchemaProvider schema)
    {
        _tuples = tuples;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(GrantRelationCommand command)
    {
        var schema = _schema.Current;
        var granter = await Granters.ReadAsync(new AccessEvaluator(schema, _graph), EntityIds.Of(command.SenderId), command.ObjectType, command.ObjectId);
        var existing = await _tuples.FindAsync(command.ObjectType, command.ObjectId, command.Relation, command.SubjectType, command.SubjectId);

        await _tuples.AddAsync(RelationTuple.Grant(schema, command.ObjectType, command.ObjectId, command.Relation, command.SubjectType,
            command.SubjectId, granter, existing is not null));
    }
}