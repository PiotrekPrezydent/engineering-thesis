namespace Dara.Clients.Sdk.Common;

// one run of a work at a time: a request while it runs asks for exactly one more run, any number of requests make one.
// The work handles its own failures, the rest goes to onError and is not tried again here; the stop ends the runs
internal sealed class CoalescingWork
{
    private readonly Func<CancellationToken, Task> _work;
    private readonly Action<Exception> _onError;
    private readonly CancellationToken _stop;
    // 0 idle, 1 running, 2 running and one more asked for
    private int _state;
    private Task _running = Task.CompletedTask;

    public CoalescingWork(Func<CancellationToken, Task> work, Action<Exception> onError, CancellationToken stop)
    {
        _work = work;
        _onError = onError;
        _stop = stop;
    }

    public bool IsIdle => Volatile.Read(ref _state) == 0;

    public void Request()
    {
        while (true)
        {
            var state = Volatile.Read(ref _state);
            if (state == 2)
                return;

            if (Interlocked.CompareExchange(ref _state, state + 1, state) != state)
                continue;

            if (state == 0)
                _running = Task.Run(RunAsync, CancellationToken.None);
            return;
        }
    }

    // waits until no run runs or is asked for
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        while (!IsIdle)
        {
            await Task.Yield();
            await _running.WaitAsync(cancellationToken);
        }
    }

    private async Task RunAsync()
    {
        do
        {
            try
            {
                await _work(_stop);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                Volatile.Write(ref _state, 0);
                return;
            }
            catch (Exception e)
            {
                _onError(e);
            }
        }
        // 1 to 0 ends, 2 to 1 runs once more
        while (Interlocked.Decrement(ref _state) > 0);
    }
}
