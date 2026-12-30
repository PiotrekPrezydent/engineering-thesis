using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ReportInstallationFailure;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// a device writes the reason of a failure itself, so it may be anything and of any length
public class FailureReasonTests
{
    private const string Emoji = "\U0001F525";

    public static TheoryData<string, string> Reasons => new()
    {
        { "  The file is damaged ", "The file is damaged" },
        { new string('a', 500), new string('a', 500) },
        { new string('a', 501), new string('a', 500) },
        { new string('a', 5000), new string('a', 500) },
        // half of a character is not text any more
        { new string('a', 499) + Emoji, new string('a', 499) },
        { new string('a', 498) + Emoji + "b", new string('a', 498) + Emoji },
        { "   ", "unknown" }
    };

    [Theory]
    [MemberData(nameof(Reasons))]
    public async Task ReasonIsKeptUpTo500Characters(string reported, string kept)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Tools", Scenario.Plugin());
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        var releaseId = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;

        await host.ExecuteAsync(new ReportInstallationFailureCommand(clientId, installationId, releaseId, reported));

        Assert.Equal(kept, Assert.Single(await Scenario.GetInstallationsAsync(host, clientId)).FailureReason);
    }
}
