using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RoleAssignments;

namespace Dara.Modules.Authorization.Application.RelationTuples.RemoveEntity;

// every tuple of the entity, as the object and as the subject (a revoked client is no member of its groups any more),
// and every additional role on it; a removed caller loses the additional roles it held too
public class RemoveEntityCommandHandler : ICommandHandler<RemoveEntityCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IRoleAssignmentRepository _assignments;
    private readonly IAuthorizationSchemaProvider _schema;

    public RemoveEntityCommandHandler(IRelationTupleRepository tuples, IRoleAssignmentRepository assignments, IAuthorizationSchemaProvider schema)
    {
        _tuples = tuples;
        _assignments = assignments;
        _schema = schema;
    }

    public async Task HandleAsync(RemoveEntityCommand command)
    {
        var schema = _schema.Current;
        IReadOnlyCollection<string> types = [command.EntityType];

        foreach (var tuple in await _tuples.GetOfEntityAsync(types, command.EntityId))
            _tuples.Remove(tuple);

        foreach (var assignment in await _assignments.GetOnOrOfAsync(types, command.EntityId, schema.IsCaller(command.EntityType)))
            _assignments.Remove(assignment);
    }
}
