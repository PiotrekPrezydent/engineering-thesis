using System.Diagnostics;
using Dara.Clients.Sdk.Configuration;

namespace Dara.Clients.Cli.UnitTests.Shell;

// the console as a script starts it: the commands come from a file or a pipe and the script reads the exit code. No
// server runs, so only commands that need none are used
public sealed class ExitCodeTests : IDisposable
{
    // a folder of its own in the local application data, next to the real clients of this computer
    private readonly string _instance = $"cli-tests-{Guid.NewGuid():N}";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ScriptWhoseCommandsAllWorkedGetsZero()
    {
        var (exitCode, output) = await RunAsync("help exit\nexit\n");

        Assert.Equal(0, exitCode);
        Assert.Contains("closing the client", output);
    }

    [Theory]
    [InlineData("no-such-command")]
    [InlineData("groups")]
    [InlineData("help 'exit")]
    public async Task FailedCommandGivesOneAndTheCommandsAfterItStillRun(string failing)
    {
        var (exitCode, output) = await RunAsync($"{failing}\nhelp exit\n");

        Assert.Equal(1, exitCode);
        Assert.Contains("aliases: quit", output);
    }

    [Fact]
    public async Task WrongArgumentsGiveTwoAndNothingStarts()
    {
        var (exitCode, output) = await RunAsync("help exit\n", "--no-such-option");

        Assert.Equal(2, exitCode);
        Assert.DoesNotContain("aliases: quit", output);
    }

    [Fact]
    public async Task SecondClientOfTheSameInstanceGivesThree()
    {
        using var first = Start();
        while (await first.StandardOutput.ReadLineAsync(Token) is { } line && !line.StartsWith("Sign in", StringComparison.Ordinal))
        {
        }

        var (exitCode, _) = await RunAsync("help exit\n");

        Assert.Equal(3, exitCode);
        first.StandardInput.Close();
        await first.WaitForExitAsync(Token);
    }

    public void Dispose()
    {
        var folder = DaraClientOptions.InstanceFolder(_instance);
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string input, params string[] arguments)
    {
        using var client = Start(arguments);
        await client.StandardInput.WriteAsync(input);
        client.StandardInput.Close();
        var output = client.StandardOutput.ReadToEndAsync(Token);
        var errors = client.StandardError.ReadToEndAsync(Token);
        await client.WaitForExitAsync(Token).WaitAsync(TimeSpan.FromSeconds(30), Token);
        return (client.ExitCode, await output + await errors);
    }

    private Process Start(params string[] arguments)
    {
        var client = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Dara.Clients.Cli.exe" : "Dara.Clients.Cli");
        return Process.Start(new ProcessStartInfo(client, ["--instance", _instance, .. arguments])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        })!;
    }
}
