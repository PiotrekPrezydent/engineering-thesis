using Dara.Clients.Sdk.Api.Http;

namespace Dara.Clients.Sdk.Plugins.Runtime;

// asks for another try after a failure, with a longer pause after every one in a row; Stop starts the pauses over
internal sealed class RetryTimer : IAsyncDisposable
{
    private static readonly TimeSpan[] Pauses =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    private readonly ITimer _timer;
    private int _tries;

    public RetryTimer(Action retry, TimeProvider timeProvider)
    {
        _timer = timeProvider.CreateTimer(_ => retry(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    // the pause it waits; a longer one the server asked for wins, up to the last pause
    public TimeSpan Start(Exception cause)
    {
        var pause = Pauses[Math.Min(_tries++, Pauses.Length - 1)];
        if (cause is DaraApiException { RetryAfter: { } asked } && asked > pause)
            pause = asked < Pauses[^1] ? asked : Pauses[^1];

        _timer.Change(pause, Timeout.InfiniteTimeSpan);
        return pause;
    }

    public void Stop()
    {
        _tries = 0;
        _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public ValueTask DisposeAsync()
    {
        return _timer.DisposeAsync();
    }
}
