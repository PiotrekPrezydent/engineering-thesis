using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.Application.Messaging;

public interface IEventBus
{
    public void Subscribe<TEvent>(IIntegrationEventHandler<TEvent> handler) where TEvent : IIntegrationEvent;
    
    public Task PublishAsync<TEvent>(TEvent @event) where TEvent : IIntegrationEvent;
}