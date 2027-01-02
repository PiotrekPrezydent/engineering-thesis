using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Contracts.Plugins.Routes;
using Dara.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

// one new release on a stub of the server and an executor that fails on its first load
public sealed class PluginRuntimeTests : IDisposable
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly TemporaryFolder _folder = new();
    private readonly PluginServer _server = new();
    private readonly FakeTimeProvider _clock = new();

    public static TheoryData<string> FailuresOfTheComputer => ["too slow", "locked file", "no access"];

    [Theory]
    [MemberData(nameof(FailuresOfTheComputer))]
    public async Task ReleaseThisComputerCouldNotLoadNowIsLoadedOnTheNextTry(string failure)
    {
        await using var runtime = await RuntimeAsync(new StubExecutor(failure switch
        {
            "too slow" => new TimeoutException("the process did not load the release"),
            "locked file" => new IOException("the file is used by another process"),
            _ => new UnauthorizedAccessException("access denied")
        }));
        await SyncAsync(runtime);
        Assert.Equal(InstallationLoadState.Failed, Assert.Single(runtime.Installations).State);

        // nobody asks for it
        _clock.Advance(TimeSpan.FromSeconds(5));

        await Eventually.WaitUntilAsync(() => Assert.Single(runtime.Installations).State == InstallationLoadState.Loaded, "the plugin loaded");
        Assert.Equal(0, _server.Failures);
    }

    [Fact]
    public async Task BrokenReleaseIsReportedOnceAndNotLoadedAgain()
    {
        var executor = new StubExecutor(new BadImageFormatException("not a plugin"));
        await using var runtime = await RuntimeAsync(executor);

        await SyncAsync(runtime);
        await SyncAsync(runtime);

        Assert.Equal(InstallationLoadState.Failed, Assert.Single(runtime.Installations).State);
        Assert.Equal(1, _server.Failures);
        Assert.Equal(1, executor.Loads);
    }

    [Fact]
    public async Task FailureTheServerDidNotTakeIsReportedAgain()
    {
        var executor = new StubExecutor(new BadImageFormatException("not a plugin"));
        await using var runtime = await RuntimeAsync(executor);
        _server.RefuseOnce(InstallationRoutes.Failure(_server.InstallationId));
        await SyncAsync(runtime);
        Assert.Equal(0, _server.Failures);

        _clock.Advance(TimeSpan.FromSeconds(5));

        await Eventually.WaitUntilAsync(() => _server.Failures == 1, "the report of the failure");
        Assert.Equal(1, executor.Loads);
    }

    // it worked before, so the server has to stop offering its methods; once it loads, they are back
    [Fact]
    public async Task ConfirmedReleaseThatStoppedLoadingIsReportedOnceAndConfirmedWhenItLoads()
    {
        _server.IsConfirmed = true;
        var executor = new StubExecutor(new FileNotFoundException("a dependency is gone"));
        await using var runtime = await RuntimeAsync(executor);

        await SyncAsync(runtime);
        executor.FailNextLoad(new BadImageFormatException("not a plugin"));
        await SyncAsync(runtime);
        Assert.Equal((InstallationLoadState.Failed, 1, true), (Assert.Single(runtime.Installations).State, _server.Failures, _server.HasFailed));

        await SyncAsync(runtime);
        Assert.Equal((InstallationLoadState.Loaded, 1, false), (Assert.Single(runtime.Installations).State, _server.Failures, _server.HasFailed));
    }

    public void Dispose() => _folder.Dispose();

    private static async Task SyncAsync(PluginRuntime runtime)
    {
        runtime.RequestSync();
        await runtime.WhenIdleAsync(Token);
    }

    private async Task<PluginRuntime> RuntimeAsync(StubExecutor executor)
    {
        return new PluginRuntime(await _server.SignInAsync(_folder.Path), new PluginFileStore(_folder.Path), PluginExecutionMode.InProcess,
            (_, _) => executor, _ => { }, _clock, NullLogger<PluginRuntime>.Instance);
    }
}
