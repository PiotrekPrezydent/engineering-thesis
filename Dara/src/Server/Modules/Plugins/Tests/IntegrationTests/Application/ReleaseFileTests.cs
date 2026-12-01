using System.Security.Cryptography;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientPlugins;
using Dara.Server.Modules.Plugins.Application.Installations.GetReleaseFile;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// the client device downloads the file of its target release by the hash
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
