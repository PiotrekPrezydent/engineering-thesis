using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.GrantRelation;

public class GrantRelationCommandHandler : ICommandHandler<GrantRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRelationGraph _graph;
    private readonly AccessSchemaStore _schema;

    public GrantRelationCommandHandler(IRelationTupleRepository tuples, IRelationGraph graph, AccessSchemaStore schema)
    {
        _tuples = tuples;
        _graph = graph;
        _schema = schema;
    }

    public async Task HandleAsync(GrantRelationCommand command)
    {
        var isDeclared = _schema.IsRelationDeclared(command.ObjectType, command.Relation, command.SubjectType);
        var isGrantable = _schema.FindGrantPermission(command.ObjectType, command.Relation) is not null;

        // what the schema refuses is refused for every object, so the access of the caller does not matter then
        var managesAccess = isDeclared && isGrantable && await new AccessEvaluator(_schema, _graph).ManagesAccessAsync(
            command.CallerId, new Resource(command.ObjectType).Ref(command.ObjectId), new Relation(command.Relation));

        var tuple = RelationTuple.Grant(command.ObjectType, command.ObjectId.ToString(), command.Relation, command.SubjectType,
            command.SubjectId.ToString(), isDeclared, isGrantable, managesAccess);

        var existing = await _tuples.FindAsync(tuple.ObjectType, tuple.ObjectId, tuple.Relation, tuple.SubjectType, tuple.SubjectId);
        if (existing is null)
            await _tuples.AddAsync(tuple);
    }
}
