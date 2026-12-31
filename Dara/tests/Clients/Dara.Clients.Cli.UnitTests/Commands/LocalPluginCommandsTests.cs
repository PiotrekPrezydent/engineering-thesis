using Dara.Clients.Cli.Commands.Plugins;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Clients.Sdk.UnitTests;

namespace Dara.Clients.Cli.UnitTests.Commands;

public class LocalPluginCommandsTests
{
    private readonly StringWriter _written = new();
    private readonly ConsoleOutput _output;

    public LocalPluginCommandsTests()
    {
        _output = new ConsoleOutput(_written, _written);
    }

    // nothing listens on this port
    [Fact]
    public async Task PluginsAreShownWhenTheServerDoesNotAnswer()
    {
        using var folder = new TemporaryFolder();
        await using var client = new DaraClient(new DaraClientOptions(new Uri("http://127.0.0.1:1"), folder.Path));
        var show = new LocalPluginCommands(client, new PluginPrinter(_output), _output).Commands.Single(c => c.Name == "mp");

        await show.RunAsync(new CommandArguments([]), TestContext.Current.CancellationToken);

        Assert.Contains("the set values of the functions could not be read", _written.ToString());
        Assert.Contains("no plugins on this client", _written.ToString());
    }

    [Fact]
    public void PluginWithoutItsEntryInTheManifestShowsItsFunctions()
    {
        var release = Guid.NewGuid();
        var lamp = new InstallationView(Guid.NewGuid(), "Lamp", release, release, InstallationLoadState.Loaded, null, ["Lamp.Shine"],
            PluginExecutionMode.InProcess);

        new PluginPrinter(_output).PrintLocal([lamp], []);

        Assert.Contains("Lamp.Shine", _written.ToString());
    }
}
