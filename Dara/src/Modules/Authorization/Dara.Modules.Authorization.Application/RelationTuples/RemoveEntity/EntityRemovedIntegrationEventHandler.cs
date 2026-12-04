using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Authorization.Application.RelationTuples.RemoveEntity;

public class EntityRemovedIntegrationEventHandler : IIntegrationEventHandler<EntityRemovedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public EntityRemovedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(EntityRemovedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new RemoveEntityCommand(integrationEvent.EntityType, integrationEvent.EntityId));
    }
}
