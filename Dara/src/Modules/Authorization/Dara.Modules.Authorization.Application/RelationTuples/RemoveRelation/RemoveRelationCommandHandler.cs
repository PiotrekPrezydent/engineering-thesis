using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.RemoveRelation;

// a repeated event, or one for a tuple that is gone, changes nothing
public class RemoveRelationCommandHandler : ICommandHandler<RemoveRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;

    public RemoveRelationCommandHandler(IRelationTupleRepository tuples)
    {
        _tuples = tuples;
    }

    public async Task HandleAsync(RemoveRelationCommand command)
    {
        var tuple = await _tuples.FindAsync(command.ObjectType, command.ObjectId, command.Relation, command.SubjectType, command.SubjectId);
        if (tuple is not null)
            _tuples.Remove(tuple);
    }
}
