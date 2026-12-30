using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationTarget;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// a new release reaches the clients of its owner at once, other accounts decide themselves
public class AutoUpdateTests
{
    [Fact]
    public async Task InstallationOfTheOwnerMovesToTheNewRelease()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        var installedReleaseId = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;

        var releaseId = await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("1.1.0"));

        await Eventually.WaitUntilAsync(
            async () => (await Scenario.GetInstallationsAsync(host, clientId)).Single().TargetReleaseId == releaseId,
            "the target is the new release");
        var installation = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(nameof(InstallationStatus.Updating), installation.Status);
        Assert.Equal(installedReleaseId, installation.InstalledReleaseId);
        Assert.False(installation.IsUpdateAvailable);
    }

    [Fact]
    public async Task InstallationOfAnotherAccountWaitsForItsConsent()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        var releaseId = await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("1.1.0"));

        await host.WaitForEmptyQueuesAsync();
        var waiting = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(nameof(InstallationStatus.Installed), waiting.Status);
        Assert.NotEqual(releaseId, waiting.TargetReleaseId);
        Assert.True(waiting.IsUpdateAvailable);

        await host.ExecuteAsync(new ChangeInstallationTargetCommand(installationId, clientId, releaseId, waiting.Update!.DocumentationId));

        var updating = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal((nameof(InstallationStatus.Updating), releaseId, false), (updating.Status, updating.TargetReleaseId, updating.IsUpdateAvailable));
    }
}
