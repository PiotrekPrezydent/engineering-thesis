using System.Security.Cryptography;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.SystemTests.Hosting;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.SystemTests.Persistence;

// the plugins ef model builds and keeps a plugin with its release, the signatures of the functions and the installation
public class PluginsPersistenceTests
{
    [Fact]
    public async Task SampleIsStoredWithItsReleaseAndInstallation()
    {
        await using var host = await ModulesHost.StartAsync(TestContext.Current.CancellationToken);
        var tokens = await host.CreateClientAsync("persisting-user");
        var file = ModulesHost.SampleFile("Files");

        var installationId = await host.InstallSampleAsync(tokens.UserId, tokens.ClientId, "Files", "Files.ListFiles");

        var installation = await ModulesHost.ReadAsync(host.PluginsRoot, model => model.Query<PluginInstallation>()
            .Include(i => i.Functions)
            .SingleAsync(i => i.Id == new PluginInstallationId(installationId)));
        var plugin = await ModulesHost.ReadAsync(host.PluginsRoot, model => model.Query<Plugin>()
            .Include(p => p.Releases)
            .SingleAsync(p => p.Id == installation.PluginId));

        var release = Assert.Single(plugin.Releases);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(file)), release.Hash);
        Assert.Equal(plugin.CurrentReleaseId, release.Id);
        Assert.Equal(["Files.CreateTextFile", "Files.DeleteFile", "Files.ListFiles", "Files.ReadTextFile"], release.Functions.Select(f => f.Name).Order());
        var create = release.FindFunction("Files.CreateTextFile")!;
        Assert.Equal(["name", "content", "overwrite", "folder"], create.Parameters.Select(p => p.Name));

        Assert.Equal(release.Id, installation.InstalledReleaseId);
        Assert.True(installation.IsEnabled);
        Assert.Equal(["Files.ListFiles"], installation.Functions.Where(f => f.IsEnabled).Select(f => f.FunctionName));
        Assert.Equal(4, installation.Functions.Count);
    }
}
