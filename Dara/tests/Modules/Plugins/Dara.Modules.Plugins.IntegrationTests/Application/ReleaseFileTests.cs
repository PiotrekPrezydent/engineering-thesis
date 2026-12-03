using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Application.Installations.GetClientPlugins;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Installations.DownloadReleaseFile;
using Dara.Modules.Plugins.Application.Installations.SetInstallationAutoUpdate;
using Dara.Modules.Plugins.Application.Installations.UpdateInstallation;
using Dara.Modules.Plugins.Application.Plugins.UploadRelease;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// the client device downloads the file of its target release, or of the release it confirmed, by the hash; the bytes come
// from the file storage server of the release and must have its hash
public class ReleaseFileTests
{
    private static Task<byte[]?> Download(PluginsModuleHost host, Guid clientId, string hash)
    {
        return host.ExecuteAsync<DownloadReleaseFileCommand, byte[]?>(new DownloadReleaseFileCommand(clientId, hash));
    }

    private static Task<DateTime?> LastValidatedAtAsync(PluginsModuleHost host, string hash)
    {
        return host.ReadAsync(model => model.Query<PluginRelease>().Where(r => r.Hash == hash).Select(r => r.LastValidatedAt).SingleAsync());
    }

    [Fact]
    public async Task OwnTargetReleaseGetsItsBytes()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var assembly = Scenario.Plugin();
        var (_, clientId, _, pluginId, _) = await Scenario.InstalledPluginAsync(host, assembly);
        var release = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single();

        var file = await Download(host, clientId, release.Hash);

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
        Assert.Equal(first, await Download(host, clientId, confirmed.Hash));
        Assert.NotNull(await Download(host, clientId, plugin.ReleaseHash));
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

        Assert.Null(await Download(host, clientId, notInstalled.Hash));
        Assert.Null(await Download(host, clientId, new string('a', 64)));
        Assert.Null(await Download(host, clientId, "../etc"));
        Assert.Null(await Download(host, otherClientId, ownHash));
    }

    [Fact]
    public async Task MatchingFileMarksItsReleaseValidated()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        var hash = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single().Hash;
        Assert.Null(await LastValidatedAtAsync(host, hash));
        var before = DateTime.UtcNow;

        Assert.NotNull(await Download(host, clientId, hash));

        var validated = await LastValidatedAtAsync(host, hash);
        Assert.NotNull(validated);
        Assert.InRange(validated.Value, before, DateTime.UtcNow);
    }

    [Fact]
    public async Task ChangedFileOnTheServerThrowsAndKeepsTheDate()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        var hash = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single().Hash;
        await Download(host, clientId, hash);
        var validated = await LastValidatedAtAsync(host, hash);
        host.Files.Replace(hash, [1, 2, 3]);

        var exception = await Assert.ThrowsAsync<ReleaseFileMismatchException>(() => Download(host, clientId, hash));

        Assert.Equal((hash, 3L), (exception.Hash, exception.Size));
        Assert.Equal(validated, await LastValidatedAtAsync(host, hash));
    }

    [Fact]
    public async Task MissingFileOnTheServerGetsNull()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        var hash = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single().Hash;
        host.Files.Remove(hash);

        Assert.Null(await Download(host, clientId, hash));
        Assert.Null(await LastValidatedAtAsync(host, hash));
    }
}
