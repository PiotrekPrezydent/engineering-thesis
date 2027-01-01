using System.Net;
using Dara.Clients.Cli.Commands.Groups;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.UnitTests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Identity.Values;

namespace Dara.Clients.Cli.UnitTests.Commands;

// nothing brings a deleted group back, so the console asks before it goes, also when it goes with its last member
public sealed class GroupCommandsTests : IAsyncDisposable
{
    private static readonly Guid GroupId = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();
    private static readonly string Read = $"GET {GroupRoutes.Group(GroupId)}";
    private static readonly string Leave = $"POST {GroupRoutes.Leave(GroupId)}";
    private static readonly string Delete = $"DELETE {GroupRoutes.Group(GroupId)}";

    private readonly TemporaryFolder _folder = new();
    private readonly StringWriter _written = new();
    private readonly LocalServer _server;
    private readonly DaraClient _client;
    private Guid[] _members = [Owner];

    public GroupCommandsTests()
    {
        _server = new LocalServer(request => request == Read ? (HttpStatusCode.OK, Group()) : (HttpStatusCode.NoContent, null));
        _client = new DaraClient(new DaraClientOptions(_server.Address, _folder.Path));
        // tests started in a terminal: the question gets no answer there
        Console.SetIn(TextReader.Null);
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        _server.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task GroupIsNotDeletedWithoutAYes()
    {
        await RunWithoutAYesAsync("group delete");
        Assert.Empty(_server.Requests);

        await RunAsync("group delete", "--yes");
        Assert.Equal([Delete], _server.Requests);
    }

    [Fact]
    public async Task LastMemberDoesNotLeaveWithoutAYes()
    {
        await RunWithoutAYesAsync("group leave");
        Assert.Equal([Read], _server.Requests);

        await RunAsync("group leave", "--yes");
        Assert.Equal([Read, Read, Leave], _server.Requests);
        Assert.Contains($"left group {GroupId}, which is deleted", _written.ToString());
    }

    [Fact]
    public async Task MemberLeavesTheOthersWithoutAQuestion()
    {
        _members = [Owner, Other];

        await RunAsync("group leave");

        Assert.Equal([Read, Leave], _server.Requests);
        Assert.Equal($"left group {GroupId}", _written.ToString().Trim());
    }

    // the code stays as it was, so the owner hears what to do about it
    [Fact]
    public async Task RemovedMemberMayComeBackUntilTheCodeChanges()
    {
        await RunAsync("group kick", Other.ToString());

        Assert.Equal([$"DELETE {GroupRoutes.Member(GroupId, Other)}"], _server.Requests);
        Assert.Contains($"group join-code {GroupId}", _written.ToString());
    }

    private Task RunAsync(string name, params string[] arguments)
    {
        var output = new ConsoleOutput(_written, _written);
        var commands = new GroupCommands(_client, new ConsolePrompt(output), new GroupPrinter(output), output);
        return commands.Commands.Single(c => c.Name == name)
            .RunAsync(new CommandArguments([GroupId.ToString(), .. arguments]), TestContext.Current.CancellationToken);
    }

    // with a redirected input the command says that it needs --yes
    private async Task RunWithoutAYesAsync(string name)
    {
        var failure = await Record.ExceptionAsync(() => RunAsync(name));
        Assert.True(failure is null or CommandUsageException, failure?.ToString());
    }

    private GroupResponse Group() => new(GroupId, "Home", Owner, "Phone", true, null, null, DateTime.UtcNow,
        _members.Select(id => new GroupMemberResponse(id, "Phone", ClientKinds.PluginHost, false, id == Owner, 0, true)).ToList());
}
