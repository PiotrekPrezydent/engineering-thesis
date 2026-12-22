namespace Dara.Clients.Sdk.UnitTests.Plugins;

public class Functions : IDisposable
{
    public static int Disposed;

    private int _calls;

    public Shade Color() => Shade.Blue;

    public void Nothing() { }

    // the state of the instance
    public int CallsOfThisInstance() => ++_calls;

    public async Task Later() => await Task.Yield();

    public async Task<string> Text(string value)
    {
        await Task.Yield();
        return value;
    }

    public ValueTask<int> Number() => ValueTask.FromResult(42);

    public TimeOnly Time() => new(7, 30);

    public string? None() => null;

    public void Fails() => throw new InvalidOperationException("the lamp is gone");

    public async Task FailsLater()
    {
        await Task.Yield();
        throw new TimeoutException("no answer");
    }

    public void Dispose() => Interlocked.Increment(ref Disposed);
}
