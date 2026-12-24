using System.Diagnostics.Metrics;
using System.Threading.Channels;

namespace Dara.Api.Hubs.Delivery;

// the hub work between the hub handlers and HubDeliveryWorker. Unbounded on purpose: a bounded channel would make the
// thread of an outbox worker wait. Enqueue never waits and never throws; the length goes to a metric. Work in the
// queue is lost at a restart, which is enough, because a client reads its state over http after every connect
public sealed class HubDeliveryQueue
{
    private static readonly Meter Meter = new("Dara.Api.Hub");

    // only HubDeliveryWorker reads, but a channel with SingleReader = true cannot count its items and the metric would
    // throw at every read
    private readonly Channel<HubDelivery> _channel = Channel.CreateUnbounded<HubDelivery>(new UnboundedChannelOptions
    {
        SingleReader = false,
        SingleWriter = false
    });

    public HubDeliveryQueue()
    {
        Meter.CreateObservableGauge("dara.hub.delivery_queue.length", () => _channel.Reader.Count);
    }

    public void Enqueue(HubDelivery delivery)
    {
        _channel.Writer.TryWrite(delivery);
    }

    public IAsyncEnumerable<HubDelivery> ReadAllAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
