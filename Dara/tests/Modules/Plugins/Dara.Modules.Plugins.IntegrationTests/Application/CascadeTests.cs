using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.Installations.Commands.InstallPlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// what leaves a client after the change that caused it was saved, by queued commands
public class CascadeTests
{
    private static Task WaitForNoInstallationsAsync(PluginsModuleHost host, Guid clientId)
    {
        return Eventually.WaitUntilAsync(
            async () => (await Scenario.GetInstallationsAsync(host, clientId)).Count == 0,
            "the installation is gone");
    }

    [Fact]
    public async Task RemovedPluginLeavesTheClient()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));

        await WaitForNoInstallationsAsync(host, clientId);
        Assert.True((await Scenario.GetPluginAsync(host, pluginId)).IsRemoved);
    }

    [Fact]
    public async Task RevokedClientLosesItsInstallations()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host);

        await host.EventBus.PublishAsync(new ClientRevokedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, userId, ClientKinds.PluginHost));

        await WaitForNoInstallationsAsync(host, clientId);
        await Assert.ThrowsAsync<ClientCannotHostPluginsException>(() => Scenario.InstallAsync(host, clientId, pluginId));
    }
}
