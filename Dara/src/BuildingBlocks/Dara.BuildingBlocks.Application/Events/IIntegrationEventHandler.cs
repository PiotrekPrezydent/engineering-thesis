using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.Application.Events;

public interface IIntegrationEventHandler;
public interface IIntegrationEventHandler<in TEvent> : IIntegrationEventHandler where TEvent : IIntegrationEvent 
{
    public Task HandleAsync(TEvent integrationEvent);
}