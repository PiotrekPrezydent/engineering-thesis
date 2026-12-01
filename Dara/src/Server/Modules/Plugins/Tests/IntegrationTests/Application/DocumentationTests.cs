using Dara.Server.Modules.Plugins.Application.Plugins.DescribeFunction;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// what the model sees changed, so every installation raises its version
public class DocumentationTests
{
    private static Task<int> ReadVersionAsync(PluginsModuleHost host, Guid installationId)
    {
        return host.ReadAsync(rm => rm
            .Query<PluginInstallation>()
            .Where(i => i.Id == new PluginInstallationId(installationId))
            .Select(i => i.Version)
            .SingleAsync(Scenario.Token));
    }

    [Fact]
    public async Task DescribingAFunctionRaisesTheInstallationVersion()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        var before = await ReadVersionAsync(host, installationId);

        await host.ExecuteAsync(new DescribeFunctionCommand(pluginId, "Tools.Run", "Runs the tool"));

        await PluginsModuleHost.WaitUntilAsync(async () => await ReadVersionAsync(host, installationId) > before, "the installation version is raised");
        var installation = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal("Runs the tool", installation.Functions.Single(f => f.Name == "Tools.Run").Description);
    }
}
