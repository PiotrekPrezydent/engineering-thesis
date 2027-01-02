using System.Collections.Concurrent;
using System.Net;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Clients.Sdk.ToolCalls;
using Dara.Clients.Sdk.UnitTests.Plugins;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Plugins.Routes;
using Dara.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Dara.Clients.Sdk.UnitTests.ToolCalls;

// the calls of one plugin on a stub of the server: each runs at most once and ends with an answer
public sealed class ToolCallRunnerTests : IAsyncDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly PluginServer _server = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly List<IAsyncDisposable> _clients = [];
    private readonly ConcurrentQueue<ToolCallEnded> _ended = [];
    private readonly ConcurrentQueue<Guid> _interrupted = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CallWaitsForItsPluginThatIsTriedAgain()
    {
        var toolCallId = _server.Assign();
        var (plugins, calls) = await ClientAsync(new StubExecutor(new IOException("the file is used by another process")));

        plugins.RequestSync();
        calls.RequestFetch();
        await plugins.WhenIdleAsync(Token);
        Assert.Equal(InstallationLoadState.Failed, Assert.Single(plugins.Installations).State);
        await AssertWaitingAsync(calls);
        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.True((await ResultAsync(toolCallId)).Succeeded);
    }

    [Fact]
    public async Task CallWaitsForAManifestThatIsReadAgain()
    {
        var toolCallId = _server.Assign();
        var (plugins, calls) = await ClientAsync(new StubExecutor());
        _server.RefuseOnce(InstallationRoutes.Manifest);

        plugins.RequestSync();
        calls.RequestFetch();
        await plugins.WhenIdleAsync(Token);
        Assert.Empty(plugins.Installations);
        await AssertWaitingAsync(calls);
        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.True((await ResultAsync(toolCallId)).Succeeded);
    }

    // the connection holds, so nothing else asks for the calls
    [Fact]
    public async Task CallsThatCouldNotBeReadAreReadAgain()
    {
        var toolCallId = _server.Assign();
        _server.RefuseOnce(ToolCallRoutes.Assigned);
        var calls = await StartAsync(new StubExecutor());
        await calls.WhenIdleAsync(Token);
        Assert.Empty(_server.Results);

        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.True((await ResultAsync(toolCallId)).Succeeded);
    }

    [Fact]
    public async Task CallOfAMethodThePluginDoesNotHaveIsRejected()
    {
        var toolCallId = _server.Assign("Sample.Other");
        await StartAsync(new StubExecutor());

        await Eventually.WaitUntilAsync(() => _server.Rejections.ContainsKey(toolCallId), "the rejection");

        Assert.Contains("Sample.Other is not available", _server.Rejections[toolCallId]);
    }

    [Fact]
    public async Task AnswerTheServerCouldNotTakeIsSentAgain()
    {
        var toolCallId = _server.Assign();
        _server.RefuseOnce(ToolCallRoutes.Result(toolCallId));
        await StartAsync(new StubExecutor());

        Assert.Equal("1", (await ResultAsync(toolCallId)).ResultJson);
    }

    [Fact]
    public async Task MethodOverItsTimeGetsACancelAndFailsItsCall()
    {
        var toolCallId = _server.Assign();
        await StartAsync(new StubExecutor { Method = UntilCancelledAsync }, TimeSpan.FromMilliseconds(100));

        var result = await ResultAsync(toolCallId);

        Assert.False(result.Succeeded);
        Assert.Contains("did not end within", result.Error);
    }

    // its method may have done its work, so the next session only says that the result is lost
    [Fact]
    public async Task EndOfTheSessionInterruptsTheCallAndTheNextOneAnswersIt()
    {
        var toolCallId = _server.Assign();
        var started = 0;
        var cancelled = new TaskCompletionSource();
        var calls = await StartAsync(new StubExecutor
        {
            Method = async cancellationToken =>
            {
                Interlocked.Increment(ref started);
                await using var _ = cancellationToken.Register(cancelled.SetResult);
                return await UntilCancelledAsync(cancellationToken);
            }
        });
        await Eventually.WaitUntilAsync(() => started == 1, "the start of the method");

        calls.InterruptAll();
        await cancelled.Task.WaitAsync(Eventually.Timeout, Token);
        await calls.WhenIdleAsync(Token);
        Assert.Empty(_server.Results);
        Assert.Empty(_ended);
        Assert.Equal([toolCallId], _interrupted);
        calls.RequestFetch();

        var result = await ResultAsync(toolCallId);
        Assert.False(result.Succeeded);
        Assert.Contains("the client stopped while the method ran", result.Error);
        Assert.Equal(1, started);
    }

    [Fact]
    public async Task StopOfTheClientInterruptsTheCallAndTheNextStartAnswersIt()
    {
        var toolCallId = _server.Assign();
        var started = 0;
        var executor = new StubExecutor
        {
            Method = cancellationToken =>
            {
                Interlocked.Increment(ref started);
                return UntilCancelledAsync(cancellationToken);
            }
        };
        var calls = await StartAsync(executor);
        await Eventually.WaitUntilAsync(() => started == 1, "the start of the method");

        _clients.Remove(calls);
        await calls.DisposeAsync();
        Assert.Equal([toolCallId], _interrupted);
        Assert.Empty(_server.Results);
        await StartAsync(executor);

        Assert.False((await ResultAsync(toolCallId)).Succeeded);
        Assert.Equal(1, started);
    }

    // the list of the calls is already on its way when the session ends: the running call must not start again and the new
    // one waits for the next session
    [Fact]
    public async Task ReadingOfASessionThatIsOverStartsNoCall()
    {
        var running = _server.Assign();
        var started = 0;
        var calls = await StartAsync(new StubExecutor
        {
            Method = cancellationToken => Interlocked.Increment(ref started) == 1 ? UntilCancelledAsync(cancellationToken) : Task.FromResult<string?>("2")
        });
        await Eventually.WaitUntilAsync(() => started == 1, "the start of the method");
        var waiting = _server.Assign();
        var release = new TaskCompletionSource();
        var read = _server.HoldCallsOnce(release.Task);
        calls.RequestFetch();
        await read.WaitAsync(Eventually.Timeout, Token);

        calls.InterruptAll();
        release.SetResult();
        await calls.WhenIdleAsync(Token);
        Assert.Equal(1, started);
        Assert.Empty(_server.Results);
        calls.RequestFetch();

        Assert.False((await ResultAsync(running)).Succeeded);
        Assert.Equal("2", (await ResultAsync(waiting)).ResultJson);
        Assert.Equal(2, started);
    }

    [Fact]
    public async Task CallWhoseAnswerCameWithoutASessionDoesNotRunAgainAfterARestart()
    {
        var toolCallId = _server.Assign();
        var runs = 0;
        var executor = new StubExecutor { Method = _ => Task.FromResult<string?>($"{Interlocked.Increment(ref runs)}") };
        // the token and the one after the refresh
        _server.RefuseOnce(ToolCallRoutes.Result(toolCallId), HttpStatusCode.Unauthorized);
        _server.RefuseOnce(ToolCallRoutes.Result(toolCallId), HttpStatusCode.Unauthorized);
        var first = await StartAsync(executor);
        await Eventually.WaitUntilAsync(() => runs == 1, "the start of the method");
        await first.WhenIdleAsync(Token);
        Assert.Empty(_server.Results);

        await StartAsync(executor);

        Assert.False((await ResultAsync(toolCallId)).Succeeded);
        Assert.Equal(1, runs);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
            await client.DisposeAsync();
        _folder.Dispose();
    }

    // a client that rejects the call has nothing more to do
    private static Task AssertWaitingAsync(ToolCallRunner calls) =>
        Assert.ThrowsAsync<TimeoutException>(() => calls.WhenIdleAsync(Token).WaitAsync(TimeSpan.FromMilliseconds(300), Token));

    private static async Task<string?> UntilCancelledAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return null;
    }

    private async Task<ToolCallRunner> StartAsync(StubExecutor executor, TimeSpan? timeout = null)
    {
        var (plugins, calls) = await ClientAsync(executor, timeout);
        plugins.RequestSync();
        calls.RequestFetch();
        return calls;
    }

    // a client on the same folder is the same client after a restart
    private async Task<(PluginRuntime Plugins, ToolCallRunner Calls)> ClientAsync(StubExecutor executor, TimeSpan? timeout = null)
    {
        var api = await _server.SignInAsync(_folder.Path);
        var plugins = new PluginRuntime(api, new PluginFileStore(_folder.Path), PluginExecutionMode.InProcess, (_, _) => executor, _ => { },
            _clock, NullLogger<PluginRuntime>.Instance);
        var calls = new ToolCallRunner(plugins, api, new ToolCallJournal(_folder.Path), timeout ?? Eventually.Timeout,
            Note, _clock, NullLogger<ToolCallRunner>.Instance);
        _clients.AddRange([calls, plugins]);
        return (plugins, calls);
    }

    private void Note(DaraClientEvent clientEvent)
    {
        if (clientEvent is ToolCallEnded ended)
            _ended.Enqueue(ended);
        else if (clientEvent is ToolCallInterrupted interrupted)
            _interrupted.Enqueue(interrupted.ToolCallId);
    }

    private async Task<ReportToolCallResultRequest> ResultAsync(Guid toolCallId)
    {
        await Eventually.WaitUntilAsync(() => _server.Results.ContainsKey(toolCallId), "the result of the call");
        return _server.Results[toolCallId];
    }
}
