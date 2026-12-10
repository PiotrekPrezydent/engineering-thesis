namespace Dara.BuildingBlocks.Integration;

public interface IIntegrationEventHandler;
public interface IIntegrationEventHandler<in TEvent> : IIntegrationEventHandler where TEvent : IIntegrationEvent 
{
    public Task HandleAsync(TEvent integrationEvent);
}