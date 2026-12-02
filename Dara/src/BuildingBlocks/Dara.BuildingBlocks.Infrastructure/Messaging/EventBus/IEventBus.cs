using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;

public interface IEventBus
{
    public void Subscribe<TEvent>(IIntegrationEventHandler<TEvent> handler) where TEvent : IIntegrationEvent;
    
    public Task PublishAsync<TEvent>(TEvent @event) where TEvent : IIntegrationEvent;
}