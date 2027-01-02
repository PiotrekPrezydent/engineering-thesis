using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using Dara.Clients.Sdk.Events.Plugins;
using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.Plugins.Execution.Isolated;
using Dara.Clients.Sdk.Plugins.Files;
using Dara.Contracts.Plugins.Responses;
using Dara.Modules.Plugins.IntegrationTests;
using Dara.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

// real processes of a plugin started from the console client, all without a window
public sealed class IsolatedPluginExecutorTests : IAsyncDisposable
{
    private const string Source = """
        using System;
        using System.Diagnostics;
        using System.IO;
        using System.Runtime.InteropServices;
        using System.Threading;
        using System.Threading.Tasks;

        public class Lamp
        {
            public int ProcessId() => Environment.ProcessId;

            public void Crash() => Environment.Exit(7);

            public void Say(string text) => Console.WriteLine(text);

            public long Window() => OperatingSystem.IsWindows() ? GetConsoleWindow() : 0;

            // a program that waits 10 s for a pipe nobody opens and ends
            public int Open()
            {
                var start = new ProcessStartInfo(Environment.ProcessPath, "--dara-plugin-process missing 1");
                start.CreateNoWindow = true;
                return Process.Start(start).Id;
            }

            public async Task<int> Shine(string started, CancellationToken cancellationToken)
            {
                File.WriteAllText(started, "");
                while (File.Exists(started))
                    await Task.Delay(10, cancellationToken);
                return Environment.ProcessId;
            }

            public async Task Stubborn(string started, bool throws, CancellationToken cancellationToken)
            {
                cancellationToken.Register(() =>
                {
                    while (!throws && File.Exists(started))
                        Thread.Sleep(10);
                    throw new InvalidOperationException("the callback failed");
                });
                await Shine(started, CancellationToken.None);
            }

            [DllImport("kernel32.dll")]
            private static extern IntPtr GetConsoleWindow();
        }
        """;

    private static readonly Guid InstallationId = Guid.NewGuid();

    private readonly TemporaryFolder _folder = new();
    private readonly Channel<PluginProcessExited> _exits = Channel.CreateUnbounded<PluginProcessExited>();
    private readonly IsolatedPluginExecutor _executor;

    public IsolatedPluginExecutorTests()
    {
        _executor = Executor(job: null);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryCallRunsInTheOneProcessOfTheInstallation()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);

        var first = await ProcessOfTheNextCallAsync();
        var second = await ProcessOfTheNextCallAsync();

        Assert.NotEqual(Environment.ProcessId, first);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task ProcessHasNoWindowAndItsOutputGoesToTheLog()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);

        Assert.Equal("0", (await CallAsync("Window")).ResultJson);
        using (var process = Process.GetProcessById(await ProcessOfTheNextCallAsync()))
            Assert.Equal(0, process.MainWindowHandle);

        await CallAsync("Say", JsonSerializer.Serialize(new { text = "zażółć 灯" }));
        await _executor.DisposeAsync();
        Assert.Contains("zażółć 灯", await File.ReadAllLinesAsync(Path.Combine(_folder.Path, "console.log"), Token));
    }

    // it has the output of the plugin process too
    [Fact]
    public async Task ProgramOpenedByThePluginStaysAndHoldsNoStop()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        using var opened = Process.GetProcessById(ProcessOf(await CallAsync("Open")));

        await _executor.UnloadAsync();

        Assert.False(opened.HasExited);
        opened.Kill();
    }

    [Fact]
    public async Task CrashOfThePluginFailsItsCallAndTheNextCallGetsANewProcess()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var crashed = await ProcessOfTheNextCallAsync();

        var outcome = await CallAsync("Crash");

        Assert.False(outcome.Succeeded);
        Assert.Equal("the plugin process ended (exit code 7)", outcome.Error);
        Assert.Equal(new PluginProcessExited(InstallationId, "Lamp", 7, true), await NextExitAsync());
        Assert.NotEqual(crashed, await ProcessOfTheNextCallAsync());
    }

    [Fact]
    public async Task PluginThatKeepsCrashingStaysStoppedUntilItsReleaseIsLoadedAgain()
    {
        var release = Release("lamp", Source);
        await _executor.LoadAsync(release, Token);

        // the process of the load and the three that replace it
        var restarts = new List<bool>();
        for (var i = 0; i < 4; i++)
        {
            await CallAsync("Crash");
            restarts.Add((await NextExitAsync()).WillRestart);
        }

        Assert.Equal([true, true, true, false], restarts);
        var refused = await CallAsync("ProcessId");
        Assert.False(refused.Succeeded);
        Assert.Contains("ended too often", refused.Error);

        // the load forgets the crashes before it
        await _executor.LoadAsync(release, Token);
        await CallAsync("Crash");
        Assert.True((await NextExitAsync()).WillRestart);
        Assert.True((await CallAsync("ProcessId")).Succeeded);
    }

    [Fact]
    public async Task NewReleaseWorksInANewProcessAndTheOldOneEnds()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var old = await ProcessOfTheNextCallAsync();

        await _executor.LoadAsync(Release("lamp-2", Source + "public class Second { }"), Token);

        Assert.NotEqual(old, await ProcessOfTheNextCallAsync());
        Assert.False(IsRunning(old));
        // an end that was asked for is no crash
        Assert.False(_exits.Reader.TryRead(out _));
    }

    [Fact]
    public async Task CallThatRunsEndsInTheOldProcessWhileTheNewOneTakesTheNextCalls()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var old = await ProcessOfTheNextCallAsync();
        var (call, started) = await ShineAsync(Token);

        await _executor.LoadAsync(Release("lamp-2", Source + "public class Second { }"), Token);
        Assert.NotEqual(old, await ProcessOfTheNextCallAsync());
        File.Delete(started);

        Assert.Equal(old, ProcessOf(await call));
        await Eventually.WaitUntilAsync(() => !IsRunning(old), "the end of the old process");
    }

    [Fact]
    public async Task UnloadStopsAnOldProcessWithItsCall()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var old = await ProcessOfTheNextCallAsync();
        var (call, _) = await ShineAsync(Token);
        await _executor.LoadAsync(Release("lamp-2", Source + "public class Second { }"), Token);

        await _executor.UnloadAsync();

        Assert.False((await call).Succeeded);
        Assert.False(IsRunning(old));
    }

    // an antivirus or a full memory may stop it, and the next try can pass
    [Fact]
    public async Task ProcessThatDoesNotStartIsNoFaultOfTheRelease()
    {
        await using var executor = new IsolatedPluginExecutor(InstallationId, "Lamp", [Path.Combine(_folder.Path, "missing.exe")], _folder.Path,
            hasWindow: false, null, _ => { }, NullLogger.Instance);

        var failure = await Assert.ThrowsAnyAsync<Exception>(() => executor.LoadAsync(Release("lamp", Source), Token));

        Assert.True(LoadFailure.IsTransient(failure), failure.ToString());
    }

    [Fact]
    public async Task ReleaseThatCannotLoadLeavesTheOldOneWorking()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var old = await ProcessOfTheNextCallAsync();

        await Assert.ThrowsAsync<InvalidDataException>(() => _executor.LoadAsync(Release("broken", [1, 2, 3]), Token));

        Assert.Equal(old, await ProcessOfTheNextCallAsync());
    }

    [Fact]
    public async Task CancelledCallEndsInThePluginAndItsProcessStays()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var process = await ProcessOfTheNextCallAsync();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var (call, _) = await ShineAsync(cancel.Token);
        await cancel.CancelAsync();

        Assert.False((await call).Succeeded);
        Assert.Equal(process, await ProcessOfTheNextCallAsync());
    }

    // the cancel runs the callbacks of the method
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallbackThatBlocksOrThrowsDoesNotHoldTheNextCalls(bool throws)
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var process = await ProcessOfTheNextCallAsync();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var started = Path.Combine(_folder.Path, "started");
        var call = CallAsync("Stubborn", JsonSerializer.Serialize(new { started, throws }), cancel.Token);
        await Eventually.WaitUntilAsync(() => File.Exists(started), "the start of the method");

        await cancel.CancelAsync();

        Assert.Equal(process, await ProcessOfTheNextCallAsync().WaitAsync(Eventually.Timeout, Token));
        File.Delete(started);
        await call.WaitAsync(Eventually.Timeout, Token);
    }

    // windows closes the job with the app, a crash of the app too
    [Fact]
    public async Task EndOfTheJobEndsThePluginProcess()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "a job object is a Windows object");
        using var job = KillOnCloseJob.Create();
        await using var executor = Executor(job);
        await executor.LoadAsync(Release("lamp", Source), Token);
        var outcome = await executor.InvokeAsync(new FunctionInvocation(Guid.NewGuid(), "ProcessId", "{}"), Token);
        Assert.True(IsRunning(ProcessOf(outcome)));

        job.Dispose();

        await Eventually.WaitUntilAsync(() => !IsRunning(ProcessOf(outcome)), "the end of the plugin process");
    }

    [Fact]
    public async Task UnloadedPluginHasNoProcess()
    {
        await _executor.LoadAsync(Release("lamp", Source), Token);
        var process = await ProcessOfTheNextCallAsync();

        await _executor.UnloadAsync();

        Assert.False(IsRunning(process));
        Assert.False((await CallAsync("ProcessId")).Succeeded);
    }

    public async ValueTask DisposeAsync()
    {
        await _executor.DisposeAsync();
        _folder.Dispose();
    }

    private IsolatedPluginExecutor Executor(KillOnCloseJob? job)
    {
        var client = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Dara.Clients.Cli.exe" : "Dara.Clients.Cli");
        return new IsolatedPluginExecutor(InstallationId, "Lamp", [client], _folder.Path, hasWindow: false, job,
            exit => _exits.Writer.TryWrite(exit), NullLogger.Instance);
    }

    private PluginRelease Release(string name, string source) => Release(name, TestAssemblies.Compile(source, name));

    private PluginRelease Release(string name, byte[] file)
    {
        var path = Path.Combine(_folder.Path, $"{name}.dll");
        File.WriteAllBytes(path, file);
        return new PluginRelease(InstallationId, "Lamp", PluginFileStore.Hash(file), path,
            [.. new[] { "ProcessId", "Crash", "Say", "Window", "Open", "Shine", "Stubborn" }.Select(method => new ManifestMethodResponse(method, "Lamp", method, [], []))]);
    }

    private Task<FunctionOutcome> CallAsync(string method, string arguments = "{}", CancellationToken? cancellation = null)
    {
        return _executor.InvokeAsync(new FunctionInvocation(Guid.NewGuid(), method, arguments), cancellation ?? Token);
    }

    // a call that runs until its file is deleted
    private async Task<(Task<FunctionOutcome> Call, string Started)> ShineAsync(CancellationToken cancellation)
    {
        var started = Path.Combine(_folder.Path, "started");
        var call = CallAsync("Shine", JsonSerializer.Serialize(new { started }), cancellation);
        await Eventually.WaitUntilAsync(() => File.Exists(started), "the start of the method");
        return (call.WaitAsync(Eventually.Timeout, Token), started);
    }

    private async Task<int> ProcessOfTheNextCallAsync() => ProcessOf(await CallAsync("ProcessId"));

    private static int ProcessOf(FunctionOutcome outcome)
    {
        Assert.True(outcome.Succeeded, outcome.Error);
        return JsonSerializer.Deserialize<int>(outcome.ResultJson!);
    }

    private async Task<PluginProcessExited> NextExitAsync()
    {
        return await _exits.Reader.ReadAsync(Token).AsTask().WaitAsync(TimeSpan.FromSeconds(30), Token);
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
