using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Authorization.Application.RelationTuples.RemoveRelation;

public class RelationRemovedIntegrationEventHandler : IIntegrationEventHandler<RelationRemovedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public RelationRemovedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(RelationRemovedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new RemoveRelationCommand(integrationEvent.ObjectType, integrationEvent.ObjectId,
            integrationEvent.Relation, integrationEvent.SubjectType, integrationEvent.SubjectId));
    }
}
