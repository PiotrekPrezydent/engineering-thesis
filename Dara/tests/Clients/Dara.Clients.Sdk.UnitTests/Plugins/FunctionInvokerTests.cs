using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Execution.Invocation;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

public class Functions : IDisposable
{
    public static int Disposed;

    public Shade Color() => Shade.Blue;

    public void Nothing() { }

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

public class FunctionInvokerTests
{
    private static readonly IReadOnlyDictionary<string, string> NoValues = new Dictionary<string, string>();

    [Theory]
    [InlineData(nameof(Functions.Color), "\"Blue\"")]
    [InlineData(nameof(Functions.Number), "42")]
    [InlineData(nameof(Functions.Time), "\"07:30:00\"")]
    public async Task ResultIsJsonInTheFormatOfTheServer(string method, string json)
    {
        var outcome = await Invoke(method);

        Assert.True(outcome.Succeeded);
        Assert.Equal(json, outcome.ResultJson);
    }

    [Theory]
    [InlineData(nameof(Functions.Nothing))]
    [InlineData(nameof(Functions.Later))]
    [InlineData(nameof(Functions.None))]
    public async Task FunctionWithoutAResultSucceedsWithNone(string method)
    {
        var outcome = await Invoke(method);

        Assert.Equal(new FunctionOutcome(true, null, null), outcome);
    }

    [Fact]
    public async Task TaskResultIsAwaitedWithTheDefaultValueOfTheManifest()
    {
        var defaultValues = new Dictionary<string, string> { ["value"] = "\"hello\"" };

        var outcome = await FunctionInvoker.InvokeAsync(typeof(Functions), typeof(Functions).GetMethod(nameof(Functions.Text))!, "{}",
            defaultValues, NoValues, CancellationToken.None);

        Assert.Equal("\"hello\"", outcome.ResultJson);
    }

    [Theory]
    [InlineData(nameof(Functions.Fails), "InvalidOperationException: the lamp is gone")]
    [InlineData(nameof(Functions.FailsLater), "TimeoutException: no answer")]
    public async Task ExceptionOfTheFunctionIsTheError(string method, string error)
    {
        var outcome = await Invoke(method);

        Assert.Equal(new FunctionOutcome(false, null, error), outcome);
    }

    [Fact]
    public async Task EveryCallGetsANewInstanceThatIsDisposed()
    {
        var before = Volatile.Read(ref Functions.Disposed);

        await Invoke(nameof(Functions.Nothing));
        await Invoke(nameof(Functions.Fails));

        Assert.Equal(before + 2, Volatile.Read(ref Functions.Disposed));
    }

    private static Task<FunctionOutcome> Invoke(string method)
    {
        return FunctionInvoker.InvokeAsync(typeof(Functions), typeof(Functions).GetMethod(method)!, "{}", NoValues, NoValues,
            CancellationToken.None);
    }
}
