namespace Dara.Api.Hubs.Delivery;

// one piece of hub work, made by a hub handler in the thread of the outbox worker of a module and done later by
// HubDeliveryWorker; Name only goes to the log
public abstract record HubDelivery(string Name)
{
    public abstract Task DeliverAsync(HubDeliveryContext context);
}
