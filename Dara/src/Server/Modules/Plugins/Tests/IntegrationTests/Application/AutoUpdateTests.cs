using Dara.Server.Modules.Plugins.Application.Installations.SetInstallationAutoUpdate;
using Dara.Server.Modules.Plugins.Application.Plugins.SetPluginAutoUpdatePolicy;
using Dara.Server.Modules.Plugins.Application.Plugins.UploadRelease;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// a new release reaches installations that follow releases, when the plugin lets it
public class AutoUpdateTests
{
    [Fact]
    public async Task InstallationWithAutoUpdateMovesToTheNewRelease()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        await host.ExecuteAsync(new SetPluginAutoUpdatePolicyCommand(pluginId, true));
        await host.ExecuteAsync(new SetInstallationAutoUpdateCommand(installationId, true));

        await host.ExecuteAsync<UploadReleaseCommand, Guid>(new UploadReleaseCommand(pluginId, Scenario.Plugin("1.1.0")));

        await PluginsModuleHost.WaitUntilAsync(
            async () => (await Scenario.GetInstallationsAsync(host, clientId)).Single().TargetVersion == "1.1.0",
            "the target is the new release");
        var installation = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(InstallationStatus.Updating, installation.Status);
        Assert.Equal("1.0.0", installation.InstalledVersion);
        Assert.Equal("1.1.0", installation.CurrentVersion);
        Assert.False(installation.IsUpdateAvailable);
    }

    [Fact]
    public async Task WithoutTheFlagOfThePluginTheTargetStaysAndAnUpdateIsAvailable()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        await host.ExecuteAsync(new SetPluginAutoUpdatePolicyCommand(pluginId, true));
        await host.ExecuteAsync(new SetInstallationAutoUpdateCommand(installationId, true));
        await host.ExecuteAsync(new SetPluginAutoUpdatePolicyCommand(pluginId, false));

        await host.ExecuteAsync<UploadReleaseCommand, Guid>(new UploadReleaseCommand(pluginId, Scenario.Plugin("1.1.0")));

        // nothing is queued, so there is nothing to wait for, only a moment for a command that should not come
        await Task.Delay(500, Scenario.Token);
        var installation = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(InstallationStatus.Installed, installation.Status);
        Assert.Equal("1.0.0", installation.TargetVersion);
        Assert.Equal("1.1.0", installation.CurrentVersion);
        Assert.True(installation.IsUpdateAvailable);
    }
}
