using System.Net;
using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.UnitTests;

namespace Dara.Clients.Cli.UnitTests.Commands;

// the console also hosts the plugins, so no command may end it
public sealed class CommandRunnerTests : IAsyncDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly StringWriter _written = new();
    private readonly DaraClient _client;
    private readonly CommandRunner _runner;

    public CommandRunnerTests()
    {
        _client = new DaraClient(new DaraClientOptions(DaraClientOptions.DefaultServerUrl, _folder.Path));
        var output = new ConsoleOutput(_written, _written);
        _runner = new CommandRunner(_client, output, new ProblemPrinter(output));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        _folder.Dispose();
    }

    public static TheoryData<Exception, string> Failures => new()
    {
        { new DaraApiException(HttpStatusCode.Conflict, "rule_broken", "the plan was rejected"), "error 409 rule_broken: the plan was rejected" },
        { new HttpRequestException("no route"), "error: no route" },
        { new OperationCanceledException(), "the server did not answer in time" },
        { new CommandUsageException("--limit takes a number"), "--limit takes a number; usage: lamp [--limit n]" },
        { new InvalidOperationException("no such state"), "error: InvalidOperationException: no such state" }
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task FailedCommandSaysWhyAndTheConsoleGoesOn(Exception failure, string shown)
    {
        Assert.False(await RunAsync(() => throw failure));

        Assert.Equal(shown, _written.ToString().Trim());
    }

    [Fact]
    public async Task CommandThatDidItsWorkSucceeds()
    {
        Assert.True(await RunAsync(() => Task.CompletedTask));

        Assert.Empty(_written.ToString());
    }

    [Fact]
    public async Task CommandThatNeedsASessionDoesNotRunWithoutOne()
    {
        var ran = false;

        Assert.False(await RunAsync(() =>
        {
            ran = true;
            return Task.CompletedTask;
        }, requiresSession: true));

        Assert.False(ran);
        Assert.StartsWith("sign in first", _written.ToString());
    }

    private Task<bool> RunAsync(Func<Task> work, bool requiresSession = false)
    {
        var command = new ConsoleCommand("lamp", "lamp [--limit n]", "", (_, _) => work()) { RequiresSession = requiresSession };
        return _runner.RunAsync(command, new CommandArguments([]), Token);
    }
}
