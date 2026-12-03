using System.Diagnostics;
using Dara.DevTools.Processes;

namespace Dara.DevTools.UnitTests;

public class DevProcessTests
{
    private sealed class CommandTarget(string arguments) : IDevTarget
    {
        public int CleanUps;

        public string Name => "test";

        public Task<ProcessStartInfo?> PrepareAsync()
        {
            return Task.FromResult<ProcessStartInfo?>(new ProcessStartInfo("cmd.exe", arguments) { UseShellExecute = false, CreateNoWindow = true });
        }

        public void CleanUp()
        {
            Interlocked.Increment(ref CleanUps);
        }
    }

    [Fact]
    public async Task ProcessThatEndsCleansUpOnceAndKeepsItsExitCode()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe");
        var target = new CommandTarget("/c exit 3");
        var process = new DevProcess(target);
        var exited = new TaskCompletionSource();
        process.Exited += _ => exited.TrySetResult();

        Assert.True(await process.StartAsync());
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.False(process.IsRunning);
        Assert.Equal(3, process.ExitCode);
        Assert.Equal(1, target.CleanUps);
    }

    [Fact]
    public async Task StopClosesTheTreeAndWaitsForTheCleanUp()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe");
        var target = new CommandTarget("/c ping -n 30 127.0.0.1 > nul");
        var process = new DevProcess(target);
        Assert.True(await process.StartAsync());
        Assert.True(process.IsRunning);

        await process.StopAsync();

        Assert.False(process.IsRunning);
        Assert.Equal(1, target.CleanUps);
    }

    [Fact]
    public async Task BoardRunsOneProcessPerName()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe");
        var board = new ProcessBoard(new StringWriter());

        var first = await board.StartAsync(new CommandTarget("/c ping -n 30 127.0.0.1 > nul"));
        var second = await board.StartAsync(new CommandTarget("/c exit 0"));
        await board.StopAllAsync();

        Assert.NotNull(first);
        Assert.Null(second);
        Assert.Empty(board.Running);
    }
}
