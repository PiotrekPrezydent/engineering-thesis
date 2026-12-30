using System.Threading.Channels;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// wakes the worker of the queue of TMessage: a message was stored, or a slot of the worker is free again;
// many signals before the worker wakes count as one, and one given while it works wakes it right after
public class QueueSignal<TMessage> where TMessage : RetryableMessage
{
    private readonly TimeProvider _timeProvider;

    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
    });

    public QueueSignal(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public void Notify() => _channel.Writer.TryWrite(true);

    // returns at the first signal, without one after the timeout; throws only when the worker stops
    public async Task WaitAsync(TimeSpan timeout, CancellationToken stoppingToken)
    {
        if (timeout <= TimeSpan.Zero)
            return;

        using var timeoutCts = new CancellationTokenSource(timeout, _timeProvider);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeoutCts.Token);

        try
        {
            await _channel.Reader.ReadAsync(linkedCts.Token);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
        }
    }
}
