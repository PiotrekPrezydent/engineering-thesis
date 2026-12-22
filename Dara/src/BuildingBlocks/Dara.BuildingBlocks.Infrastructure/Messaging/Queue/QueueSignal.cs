using System.Threading.Channels;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// wakes the worker of the queue of TMessage: a message was stored, or a slot of the worker is free again;
// many signals before the worker wakes count as one, and one given while it works wakes it right after
public class QueueSignal<TMessage> where TMessage : RetryableMessage
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
    });

    public void Notify() => _channel.Writer.TryWrite(true);

    public async Task WaitAsync(CancellationToken ct) => await _channel.Reader.ReadAsync(ct);
}
