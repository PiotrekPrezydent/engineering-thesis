using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.EstablishRelation;

// a repeated event changes nothing; a relation no module declares is an error of the module that sent the event, so
// the command fails and is retried and parked like any failing internal command
public class EstablishRelationCommandHandler : ICommandHandler<EstablishRelationCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IAuthorizationSchemaProvider _schema;

    public EstablishRelationCommandHandler(IRelationTupleRepository tuples, IAuthorizationSchemaProvider schema)
    {
        _tuples = tuples;
        _schema = schema;
    }

    public async Task HandleAsync(EstablishRelationCommand command)
    {
        var tuple = RelationTuple.Establish(_schema.Current, command.ObjectType, command.ObjectId, command.Relation, command.SubjectType,
            command.SubjectId);
        if (await _tuples.FindAsync(command.ObjectType, command.ObjectId, command.Relation, command.SubjectType, command.SubjectId) is not null)
            return;

        await _tuples.AddAsync(tuple);
    }
}
