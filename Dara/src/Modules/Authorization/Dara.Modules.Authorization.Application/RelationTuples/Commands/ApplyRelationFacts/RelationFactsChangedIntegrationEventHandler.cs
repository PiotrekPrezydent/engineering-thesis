using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.ApplyRelationFacts;

// only queues the command: nothing that waits on this event may wait for the graph
public class RelationFactsChangedIntegrationEventHandler : IIntegrationEventHandler<RelationFactsChangedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public RelationFactsChangedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(RelationFactsChangedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new ApplyRelationFactsCommand(integrationEvent.Module, integrationEvent.SourceSequence, integrationEvent.Facts));
    }
}
