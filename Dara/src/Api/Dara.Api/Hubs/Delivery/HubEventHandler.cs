using Dara.BuildingBlocks.Integration;

namespace Dara.Api.Hubs.Delivery;

// the base of the hub handlers (Modules/*/Notifications/): the bus calls them in the thread of the outbox worker of
// the sending module, so they do no I/O, no query and no send to the hub; they only turn the data of the event (the
// receivers are in it) into hub work and put it into the queue. A repeated event (a retry of the outbox message after
// another subscriber failed) gives the same signal twice, which does no harm
public abstract class HubEventHandler<TEvent> : IIntegrationEventHandler<TEvent> where TEvent : IIntegrationEvent
{
    private readonly HubDeliveryQueue _queue;

    protected HubEventHandler(HubDeliveryQueue queue)
    {
        _queue = queue;
    }

    public Task HandleAsync(TEvent integrationEvent)
    {
        foreach (var delivery in Deliveries(integrationEvent))
            _queue.Enqueue(delivery);

        return Task.CompletedTask;
    }

    protected abstract IEnumerable<HubDelivery> Deliveries(TEvent integrationEvent);
}
