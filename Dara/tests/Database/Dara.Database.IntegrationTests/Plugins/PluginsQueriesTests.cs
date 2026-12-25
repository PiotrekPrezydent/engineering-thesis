using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServers;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Database.IntegrationTests.Plugins;

// the lists of the module as sql
public class PluginsQueriesTests(LocalDbInstance sqlServer)
{
    [Fact]
    public async Task PluginsAreListedByServerAndNameWithoutTheRemovedAndTheHiddenOnes()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var (home, archive) = (PluginsData.DefaultServer("Home"), PluginsData.Server("Archive"));
        var (light, camera, old) = (PluginsData.Plugin(home, "Light"), PluginsData.Plugin(home, "Camera"), PluginsData.Plugin(archive, "Old"));
        var (removed, hidden) = (PluginsData.Plugin(home, "Removed"), PluginsData.Plugin(home, "Hidden"));
        removed.Remove();
        await module.AddAsync(home, archive, light, camera, old, removed, hidden);
        var visible = new[] { light, camera, old, removed }.Select(p => p.Id.Value).ToList();

        var all = await module.QueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(new GetPluginsQuery(visible, null, null));
        var ofHome = await module.QueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(new GetPluginsQuery(visible, home.Id.Value, null));

        Assert.Equal([("Archive", "Old"), ("Home", "Camera"), ("Home", "Light")], all.Select(p => (p.ServerName, p.Name)));
        Assert.Equal(["Camera", "Light"], ofHome.Select(p => p.Name));
    }

    [Fact]
    public async Task ListForAClientSaysWhatItHasInstalled()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var server = PluginsData.DefaultServer();
        var (installed, other) = (PluginsData.Plugin(server, "Installed"), PluginsData.Plugin(server, "Other"));
        var (phone, tablet) = (PluginsData.Subscriber(), PluginsData.Subscriber());
        await module.AddAsync(server, installed, other, phone, tablet, PluginInstallation.Create(phone, installed), PluginInstallation.Create(tablet, other));
        var ids = new[] { installed.Id.Value, other.Id.Value };

        var plugins = await module.QueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(new GetPluginsQuery(ids, null, phone.Id.Value));
        var ofAnUnknownClient = await module.QueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(new GetPluginsQuery(ids, null, Guid.NewGuid()));

        Assert.Equal([("Installed", (bool?)true), ("Other", false)], plugins.Select(p => (p.Name, p.IsInstalled)));
        Assert.Empty(ofAnUnknownClient);
    }

    [Fact]
    public async Task ServersAreListedByNameWithTheNumberOfTheirLivePlugins()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var (common, own, removed, hidden) = (PluginsData.DefaultServer("Common"), PluginsData.Server("Attic"), PluginsData.Server("Removed"), PluginsData.Server("Hidden"));
        removed.Remove(0);
        var gone = PluginsData.Plugin(common, "Gone");
        gone.Remove();
        await module.AddAsync(common, own, removed, hidden, PluginsData.Plugin(common, "A"), PluginsData.Plugin(common, "B"), gone);

        // everybody sees the default server
        var servers = await module.QueryAsync<GetStorageServersQuery, List<StorageServerDto>>(new GetStorageServersQuery([own.Id.Value, removed.Id.Value]));

        Assert.Equal([("Attic", 0), ("Common", 2)], servers.Select(s => (s.Name, s.LivePluginCount)));
    }
}
