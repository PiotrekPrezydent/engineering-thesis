namespace Dara.Testing;

// waits for the effect of work in the background, never for an amount of time; the limit is one for all tests and only a
// failing test reaches it. It is long because many tests share the computer: a simple one on a database takes over ten seconds
public static class Eventually
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    public static Task WaitUntilAsync(Func<bool> condition, string description) =>
        WaitUntilAsync(() => Task.FromResult(condition()), description);

    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string description)
    {
        await WaitForAsync(async () => await condition() ? description : null, description);
    }

    // the first value that is not null
    public static async Task<T> WaitForAsync<T>(Func<Task<T?>> find, string description) where T : class
    {
        using var timeoutCts = new CancellationTokenSource(Timeout);

        while (true)
        {
            if (await find() is { } found)
                return found;

            try
            {
                await Task.Delay(PollInterval, timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"not met within {Timeout.TotalSeconds} s: {description}");
            }
        }
    }
}
