using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Infrastructure.PluginInstallations;
using Dara.Modules.Plugins.Infrastructure.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Plugins;

// two requests that found no such value yet: the module checked both, only the database can refuse the second one
public class PluginsUniqueValuesTests(LocalDbInstance sqlServer)
{
    [Fact]
    public async Task AccountHasOnePluginOfANameOnAServer()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var server = PluginsData.DefaultServer();
        var ownerId = PluginsData.NewUserId();
        await module.AddAsync(server);

        await module.AssertSecondIsRefusedAsync(PluginEntityTypeConfiguration.OneNamePerOwnerOnServerIndex,
            services => AddAsync(services, PluginsData.Plugin(server, "Files", ownerId)),
            services => AddAsync(services, PluginsData.Plugin(server, "Files", ownerId)));
    }

    [Fact]
    public async Task SameNameIsFreeForAnotherAccountOnAnotherServerAndAfterARemoval()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var (server, otherServer) = (PluginsData.DefaultServer(), PluginsData.Server());
        var ownerId = PluginsData.NewUserId();
        var removed = PluginsData.Plugin(server, "Files", ownerId);
        removed.Remove();
        var removedEarlier = PluginsData.Plugin(server, "Files", ownerId);
        removedEarlier.Remove();
        await module.AddAsync(server, otherServer, removed, removedEarlier, PluginsData.Plugin(server, "Files", ownerId));

        await module.AddAsync(PluginsData.Plugin(server), PluginsData.Plugin(otherServer, "Files", ownerId));

        Assert.Equal([["5"]], await module.Database.ReadAsync("SELECT COUNT(*) FROM Plugins WHERE Name = 'Files'"));
    }

    [Fact]
    public async Task ClientInstallsAPluginOnce()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var server = PluginsData.DefaultServer();
        var plugin = PluginsData.Plugin(server);
        var (phone, tablet) = (PluginsData.Subscriber(), PluginsData.Subscriber());
        await module.AddAsync(server, plugin, phone, tablet, PluginInstallation.Create(tablet, plugin));

        await module.AssertSecondIsRefusedAsync(PluginInstallationEntityTypeConfiguration.OnePluginPerSubscriberIndex,
            services => AddAsync(services, PluginInstallation.Create(phone, plugin)),
            services => AddAsync(services, PluginInstallation.Create(phone, plugin)));
    }

    // two hosts starting at once on an empty database
    [Fact]
    public async Task ThereIsOneDefaultServerAndAnyNumberOfOthers()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        await module.AddAsync(PluginsData.Server(), PluginsData.Server());

        await module.AssertSecondIsRefusedAsync("IX_FileStorageServers_IsDefault",
            services => AddAsync(services, PluginsData.DefaultServer("First")),
            services => AddAsync(services, PluginsData.DefaultServer("Second")));
    }

    private static async Task AddAsync(IServiceProvider services, object entity) =>
        await services.GetRequiredService<DbContext>().AddAsync(entity, TestContext.Current.CancellationToken);
}
