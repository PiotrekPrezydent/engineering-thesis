using Dara.Server.Modules.Identity.Integration;
using Dara.Server.Modules.Plugins.Application.Collections.UnsubscribeCollection;
using Dara.Server.Modules.Plugins.Application.Plugins.RemovePlugin;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// what leaves a client after the change that caused it was saved, by queued commands
public class CascadeTests
{
    private static Task WaitForNoInstallationsAsync(PluginsModuleHost host, Guid clientId)
    {
        return PluginsModuleHost.WaitUntilAsync(
            async () => (await Scenario.GetInstallationsAsync(host, clientId)).Count == 0,
            "the installation is gone");
    }

    [Fact]
    public async Task RemovedPluginLeavesTheClient()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));

        await WaitForNoInstallationsAsync(host, clientId);
        Assert.True((await Scenario.GetPluginAsync(host, pluginId)).IsRemoved);
    }

    [Fact]
    public async Task UnsubscribedCollectionLeavesTheClient()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId, collectionId, _, _) = await Scenario.InstalledPluginAsync(host);

        await host.ExecuteAsync(new UnsubscribeCollectionCommand(userId, collectionId));

        await WaitForNoInstallationsAsync(host, clientId);
    }

    [Fact]
    public async Task RevokedClientLosesItsInstallations()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId, _, _, _) = await Scenario.InstalledPluginAsync(host);

        await host.EventBus.PublishAsync(new UserClientRevokedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, userId));

        await WaitForNoInstallationsAsync(host, clientId);
    }
}
