using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Application.Installations.ConfirmInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallationFunction;
using Dara.Server.Modules.Plugins.Application.Installations.GetAvailablePlugins;
using Dara.Server.Modules.Plugins.Application.Installations.ReportInstallationFailure;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// a plugin goes from the collection to a client: install, confirm by the client, switch on
public class InstallationFlowTests
{
    [Fact]
    public async Task InstallConfirmEnableAndEnableFunction()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var collectionId = await Scenario.CreateCollectionAsync(host, userId);
        var pluginId = await Scenario.AddPluginAsync(host, collectionId, "Lights", Scenario.Sample("Lights"));

        var available = Assert.Single(await host.QueryAsync<GetAvailablePluginsQuery, IReadOnlyList<AvailablePluginDto>>(new GetAvailablePluginsQuery(clientId)));
        Assert.Equal(pluginId, available.PluginId);
        Assert.False(available.IsInstalled);

        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);

        var pending = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(installationId, pending.Id);
        Assert.Equal(InstallationStatus.Pending, pending.Status);
        Assert.Empty(pending.Functions);
        Assert.False(pending.IsEnabled);
        Assert.True(Assert.Single(await host.QueryAsync<GetAvailablePluginsQuery, IReadOnlyList<AvailablePluginDto>>(new GetAvailablePluginsQuery(clientId))).IsInstalled);

        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        var installed = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(InstallationStatus.Installed, installed.Status);
        Assert.Equal("1.0.0", installed.InstalledVersion);
        Assert.Equal(3, installed.Functions.Count);
        Assert.All(installed.Functions, f => Assert.False(f.IsEnabled));
        Assert.All(installed.Functions, f => Assert.False(string.IsNullOrWhiteSpace(f.Description)));

        await host.ExecuteAsync(new EnableInstallationCommand(installationId));
        await host.ExecuteAsync(new EnableInstallationFunctionCommand(installationId, "Lights.Switch"));

        var enabled = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.True(enabled.IsEnabled);
        Assert.Equal(["Lights.Switch"], enabled.Functions.Where(f => f.IsEnabled).Select(f => f.Name));
    }

    [Fact]
    public async Task ConfirmationWithAWrongHashThrows()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var collectionId = await Scenario.CreateCollectionAsync(host, userId);
        var pluginId = await Scenario.AddPluginAsync(host, collectionId, "Tools", Scenario.Plugin());
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        var releaseId = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;

        await Assert.ThrowsAsync<BuisnessRuleValidationException>(
            () => host.ExecuteAsync(new ConfirmInstallationCommand(clientId, installationId, releaseId, new string('0', 64))));

        Assert.Equal(InstallationStatus.Pending, Assert.Single(await Scenario.GetInstallationsAsync(host, clientId)).Status);
    }

    [Fact]
    public async Task InstallationOfAnotherClientIsNotFound()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        var release = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single();

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => host.ExecuteAsync(new ConfirmInstallationCommand(Guid.NewGuid(), installationId, release.Id, release.Hash)));
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => host.ExecuteAsync(new ReportInstallationFailureCommand(Guid.NewGuid(), installationId, release.Id, "boom")));

        Assert.Equal(InstallationStatus.Installed, Assert.Single(await Scenario.GetInstallationsAsync(host, clientId)).Status);
    }

    [Fact]
    public async Task PluginOfACollectionTheOwnerDidNotSubscribeCannotBeInstalled()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId) = await Scenario.RegisterAccountAsync(host);
        var foreignCollectionId = await Scenario.CreateCollectionAsync(host, Guid.NewGuid(), "Foreign");
        var pluginId = await Scenario.AddPluginAsync(host, foreignCollectionId, "Tools", Scenario.Plugin());

        await Assert.ThrowsAsync<BuisnessRuleValidationException>(() => Scenario.InstallAsync(host, clientId, pluginId));

        Assert.Empty(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Empty(await host.QueryAsync<GetAvailablePluginsQuery, IReadOnlyList<AvailablePluginDto>>(new GetAvailablePluginsQuery(clientId)));
    }

    [Fact]
    public async Task FailureReportMakesTheInstallationFailed()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var collectionId = await Scenario.CreateCollectionAsync(host, userId);
        var pluginId = await Scenario.AddPluginAsync(host, collectionId, "Music", Scenario.Sample("Music"));
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        var releaseId = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;

        await host.ExecuteAsync(new ReportInstallationFailureCommand(clientId, installationId, releaseId, "no disk space"));

        var failed = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(InstallationStatus.Failed, failed.Status);
        Assert.Equal("no disk space", failed.FailureReason);
    }
}
