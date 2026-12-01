using System.Security.Cryptography;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientPlugins;
using Dara.Server.Modules.Plugins.Application.Installations.GetReleaseFile;
using Dara.Server.Modules.Plugins.Application.Installations.SetInstallationAutoUpdate;
using Dara.Server.Modules.Plugins.Application.Installations.UpdateInstallation;
using Dara.Server.Modules.Plugins.Application.Plugins.UploadRelease;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// the client device downloads the file of its target release, or of the release it confirmed, by the hash
public class ReleaseFileTests
{
    [Fact]
    public async Task OwnTargetReleaseGetsItsBytes()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var assembly = Scenario.Plugin();
        var (_, clientId, _, pluginId, _) = await Scenario.InstalledPluginAsync(host, assembly);
        var release = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single();

        var file = await host.QueryAsync<GetReleaseFileQuery, byte[]?>(new GetReleaseFileQuery(clientId, release.Hash));

        Assert.Equal(assembly, file);
        Assert.Equal(release.Hash, Convert.ToHexStringLower(SHA256.HashData(file!)));
    }

    [Fact]
    public async Task ConfirmedReleaseStaysDownloadableUntilTheUpdateIsConfirmed()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var first = Scenario.Plugin();
        var (_, clientId, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host, first);
        await host.ExecuteAsync(new SetInstallationAutoUpdateCommand(installationId, false));
        var confirmed = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single();
        var nextReleaseId = await host.ExecuteAsync<UploadReleaseCommand, Guid>(new UploadReleaseCommand(pluginId, Scenario.Plugin("2.0.0")));
        await host.WaitForCascadesAsync();
        await host.ExecuteAsync(new UpdateInstallationCommand(installationId, nextReleaseId));

        var plugin = Assert.Single(await host.QueryAsync<GetClientPluginsQuery, IReadOnlyList<ClientPluginDto>>(new GetClientPluginsQuery(clientId)));
        Assert.Equal((nextReleaseId, confirmed.Id), (plugin.ReleaseId, plugin.InstalledReleaseId));
        Assert.Equal(first, await host.QueryAsync<GetReleaseFileQuery, byte[]?>(new GetReleaseFileQuery(clientId, confirmed.Hash)));
        Assert.NotNull(await host.QueryAsync<GetReleaseFileQuery, byte[]?>(new GetReleaseFileQuery(clientId, plugin.ReleaseHash)));
    }

    [Fact]
    public async Task PendingInstallationHasNoInstalledRelease()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var collectionId = await Scenario.CreateCollectionAsync(host, userId);
        var pluginId = await Scenario.AddPluginAsync(host, collectionId, "Tools", Scenario.Plugin());
        await Scenario.InstallAsync(host, clientId, pluginId);

        var plugin = Assert.Single(await host.QueryAsync<GetClientPluginsQuery, IReadOnlyList<ClientPluginDto>>(new GetClientPluginsQuery(clientId)));
        Assert.Equal((null, null), (plugin.InstalledReleaseId, plugin.InstalledReleaseHash));
        Assert.Empty(plugin.Functions);
    }

    [Fact]
    public async Task ForeignOrUnknownHashGetsNull()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, collectionId, _, _) = await Scenario.InstalledPluginAsync(host);
        var otherPluginId = await Scenario.AddPluginAsync(host, collectionId, "Other", Scenario.Plugin(members: "public class Other { public void Go() { } }"));
        var notInstalled = (await Scenario.GetPluginAsync(host, otherPluginId)).Releases.Single();
        var (_, otherClientId) = await Scenario.RegisterAccountAsync(host);
        var ownHash = (await host.QueryAsync<GetClientPluginsQuery, IReadOnlyList<ClientPluginDto>>(
            new GetClientPluginsQuery(clientId))).Single().ReleaseHash;

        Assert.Null(await host.QueryAsync<GetReleaseFileQuery, byte[]?>(new GetReleaseFileQuery(clientId, notInstalled.Hash)));
        Assert.Null(await host.QueryAsync<GetReleaseFileQuery, byte[]?>(new GetReleaseFileQuery(clientId, new string('a', 64))));
        Assert.Null(await host.QueryAsync<GetReleaseFileQuery, byte[]?>(new GetReleaseFileQuery(clientId, "../etc")));
        Assert.Null(await host.QueryAsync<GetReleaseFileQuery, byte[]?>(new GetReleaseFileQuery(otherClientId, ownHash)));
    }
}
