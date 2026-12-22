using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration;

namespace Dara.Testing;

// keeps the events a module publishes, in the order of the bus; only the types the test host asked for
public class PublishedEvents
{
    private readonly List<IIntegrationEvent> _events = new();
    private readonly Lock _lock = new();

    // the workers of the module publish on their own threads
    public IReadOnlyList<IIntegrationEvent> All
    {
        get
        {
            lock (_lock)
                return _events.ToList();
        }
    }

    public PublishedEvents Record<TEvent>(IEventBus eventBus) where TEvent : IIntegrationEvent
    {
        eventBus.Subscribe(new Recorder<TEvent>(this));
        return this;
    }

    public IReadOnlyList<TEvent> Of<TEvent>() where TEvent : IIntegrationEvent => All.OfType<TEvent>().ToList();

    public Task<TEvent> WaitForAsync<TEvent>(Func<TEvent, bool> match, string description) where TEvent : class, IIntegrationEvent =>
        Eventually.WaitForAsync(() => Task.FromResult(Of<TEvent>().FirstOrDefault(match)), description);

    private void Add(IIntegrationEvent integrationEvent)
    {
        lock (_lock)
            _events.Add(integrationEvent);
    }

    private class Recorder<TEvent>(PublishedEvents events) : IIntegrationEventHandler<TEvent> where TEvent : IIntegrationEvent
    {
        public Task HandleAsync(TEvent integrationEvent)
        {
            events.Add(integrationEvent);
            return Task.CompletedTask;
        }
    }
}
