using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.RemoveEntity;

// every tuple of the entity, as the object and as the subject (a revoked client is no member of its groups any more)
public class RemoveEntityCommandHandler : ICommandHandler<RemoveEntityCommand>
{
    private readonly IRelationTupleRepository _tuples;

    public RemoveEntityCommandHandler(IRelationTupleRepository tuples)
    {
        _tuples = tuples;
    }

    public async Task HandleAsync(RemoveEntityCommand command)
    {
        foreach (var tuple in await _tuples.GetOfEntityAsync(command.EntityType, command.EntityId))
            _tuples.Remove(tuple);
    }
}