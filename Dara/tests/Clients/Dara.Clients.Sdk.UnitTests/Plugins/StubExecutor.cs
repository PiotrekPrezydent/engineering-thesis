using Dara.Clients.Sdk.Plugins.Execution;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

// an executor whose next load may fail and whose methods do what the test says
internal sealed class StubExecutor(Exception? firstLoad = null) : IPluginExecutor
{
    private Exception? _next = firstLoad;
    private int _loads;

    public int Loads => _loads;

    public void FailNextLoad(Exception failure) => _next = failure;

    public Func<CancellationToken, Task<string?>> Method { get; init; } = _ => Task.FromResult<string?>("1");

    public Task<IReadOnlyDictionary<string, string>> LoadAsync(PluginRelease release, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _loads);
        return Interlocked.Exchange(ref _next, null) is { } failure
            ? Task.FromException<IReadOnlyDictionary<string, string>>(failure)
            : Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
    }

    public async Task<FunctionOutcome> InvokeAsync(FunctionInvocation invocation, CancellationToken cancellationToken) =>
        new(true, await Method(cancellationToken), null);

    public Task UnloadAsync() => Task.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
