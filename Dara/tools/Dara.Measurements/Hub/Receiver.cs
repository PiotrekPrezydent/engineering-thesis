using System.Collections.Concurrent;
using System.Diagnostics;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Events.Connection;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Contracts.Notifications;

namespace Dara.Measurements.Hub;

// one client that only writes down when a message came; everything else happens after the traffic
public sealed class Receiver
{
    private readonly ConcurrentQueue<(Guid MessageId, long At)> _signals = new();
    private int _disconnects;

    public Receiver(int number, DaraClient client)
    {
        Number = number;
        Client = client;
        client.EventRaised += e =>
        {
            var now = Stopwatch.GetTimestamp();
            if (e is HubNotificationReceived { Payload: GroupMessageReceivedNotification message })
                _signals.Enqueue((message.MessageId, now));
            else if (e is ConnectionChanged && !client.IsConnected)
                Interlocked.Increment(ref _disconnects);
        };
    }

    public int Number { get; }
    public DaraClient Client { get; }
    public int SignalCount => _signals.Count;
    public int Disconnects => Volatile.Read(ref _disconnects);

    public bool Has(Guid messageId) => _signals.Any(s => s.MessageId == messageId);

    // the first signal of every message
    public IReadOnlyDictionary<Guid, long> Signals()
    {
        var signals = new Dictionary<Guid, long>();
        foreach (var (id, at) in _signals)
            signals.TryAdd(id, at);
        return signals;
    }
}
