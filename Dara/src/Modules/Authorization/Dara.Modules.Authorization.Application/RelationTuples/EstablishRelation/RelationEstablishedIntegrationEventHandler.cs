using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Authorization.Application.RelationTuples.EstablishRelation;

public class RelationEstablishedIntegrationEventHandler : IIntegrationEventHandler<RelationEstablishedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public RelationEstablishedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(RelationEstablishedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new EstablishRelationCommand(integrationEvent.ObjectType, integrationEvent.ObjectId,
            integrationEvent.Relation, integrationEvent.SubjectType, integrationEvent.SubjectId));
    }
}
