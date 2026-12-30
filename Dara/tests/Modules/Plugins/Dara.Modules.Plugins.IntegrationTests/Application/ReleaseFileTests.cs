using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetReleaseFile;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// the client device downloads the file of its target release, or of the release it confirmed, by the hash; the bytes come
// from the file storage server of the plugin and must have its hash
public class ReleaseFileTests
{
    private static async Task<byte[]?> Download(PluginsModuleHost host, Guid clientId, string hash)
    {
        await using var stream = await host.QueryAsync<GetReleaseFileQuery, Stream?>(new GetReleaseFileQuery(clientId, hash));
        if (stream is null)
        {
            return null;
        }

        using var bytes = new MemoryStream();
        await stream.CopyToAsync(bytes);
        return bytes.ToArray();
    }

    [Fact]
    public async Task OwnTargetReleaseGetsItsBytes()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var assembly = Scenario.Plugin();
        var (userId, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host, assembly);
        var release = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single();

        var file = await Download(host, clientId, release.Hash);

        Assert.Equal(assembly, file);
        Assert.Equal(release.Hash, Convert.ToHexStringLower(SHA256.HashData(file!)));
        Assert.Equal([$"{host.DefaultServer.Url}/users/{userId}/{pluginId}/{release.Id}.dll"], host.Files.Keys);
    }

    [Fact]
    public async Task ConfirmedReleaseStaysDownloadableUntilTheUpdateIsConfirmed()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var first = Scenario.Plugin();
        var (_, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host, first);
        var confirmed = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single();
        var nextReleaseId = await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("2.0.0"));
        await host.WaitForEmptyQueuesAsync();

        var entry = Assert.Single(await Scenario.GetManifestAsync(host, clientId));
        Assert.Equal((nextReleaseId, confirmed.Id), (entry.ReleaseId, entry.InstalledReleaseId));
        Assert.Equal(first, await Download(host, clientId, confirmed.Hash));
        Assert.NotNull(await Download(host, clientId, entry.ReleaseHash));
    }

    [Fact]
    public async Task PendingInstallationHasNoInstalledRelease()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Tools", Scenario.Plugin());
        await Scenario.InstallAsync(host, clientId, pluginId);

        var entry = Assert.Single(await Scenario.GetManifestAsync(host, clientId));
        Assert.Equal((null, null), (entry.InstalledReleaseId, entry.InstalledReleaseHash));
        Assert.Empty(entry.Methods);
    }

    [Fact]
    public async Task ForeignOrUnknownHashGetsNull()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId, _, _) = await Scenario.InstalledPluginAsync(host);
        var otherPluginId = await Scenario.AddPluginAsync(host, userId, "Other", Scenario.Plugin(members: "public class Other { public void Go() { } }"));
        var notInstalled = (await Scenario.GetPluginAsync(host, otherPluginId)).Releases.Single();
        var (_, otherClientId) = await Scenario.RegisterAccountAsync(host);
        var ownHash = (await Scenario.GetManifestAsync(host, clientId)).Single().ReleaseHash;

        Assert.Null(await Download(host, clientId, notInstalled.Hash));
        Assert.Null(await Download(host, clientId, new string('a', 64)));
        Assert.Null(await Download(host, clientId, "../etc"));
        Assert.Null(await Download(host, otherClientId, ownHash));
    }

    [Fact]
    public async Task ChangedFileOnTheServerThrows()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        var hash = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single().Hash;
        host.Files.Replace(hash, [1, 2, 3]);

        var exception = await Assert.ThrowsAsync<ReleaseFileMismatchException>(() => Download(host, clientId, hash));

        Assert.Equal((hash, 3L), (exception.Hash, exception.Size));
    }

    [Fact]
    public async Task MissingFileOnTheServerGetsNull()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        var hash = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single().Hash;
        host.Files.Remove(hash);

        Assert.Null(await Download(host, clientId, hash));
    }
}
