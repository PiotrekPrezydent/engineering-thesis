using Dara.BuildingBlocks.Application.Exceptions;
using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.Extensions.DependencyInjection;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests.Plugins;

// two requests that read the same state: the first save wins and the second one is refused
public class PluginsParallelChangesTests(LocalDbInstance sqlServer)
{
    // the files of the plugin would stay on a server nobody has
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RemovedServerHasNoPluginAddedMeanwhile(bool pluginFirst)
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var saved = PluginsData.Server();
        await module.AddAsync(saved);

        var refused = pluginFirst ? await module.RaceAsync(AddPluginAsync, RemoveServerAsync) : await module.RaceAsync(RemoveServerAsync, AddPluginAsync);

        Assert.IsType<ConcurrencyConflictException>(refused);
        Assert.Equal([[pluginFirst ? "False" : "True", pluginFirst ? "1" : "0"]],
            await module.Database.ReadAsync("SELECT IsRemoved, (SELECT COUNT(*) FROM Plugins) FROM FileStorageServers"));

        async Task AddPluginAsync(IServiceProvider services)
        {
            var server = await services.GetRequiredService<IFileStorageServerRepository>().GetByIdAsync(saved.Id);
            await services.GetRequiredService<IPluginRepository>().AddAsync(PluginsData.Plugin(server));
        }

        async Task RemoveServerAsync(IServiceProvider services)
        {
            var server = await services.GetRequiredService<IFileStorageServerRepository>().GetByIdAsync(saved.Id);
            server.Remove(await services.GetRequiredService<IPluginRepository>().CountLiveOnServerAsync(saved.Id));
        }
    }

    [Fact]
    public async Task ChangeOfAPluginIsNotLostUnderAnotherOne()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var server = PluginsData.DefaultServer();
        var saved = PluginsData.Plugin(server);
        await module.AddAsync(server, saved);

        var refused = await module.RaceAsync(
            async services => (await GetPluginAsync(services)).ChangeDetails([], "First", null),
            async services => (await GetPluginAsync(services)).ChangeDetails([], "Second", null));

        Assert.IsType<ConcurrencyConflictException>(refused);
        Assert.Equal("First", (await module.ReadAsync(GetPluginAsync)).Name);

        Task<Plugin> GetPluginAsync(IServiceProvider services) => services.GetRequiredService<IPluginRepository>().GetByIdAsync(saved.Id);
    }

    // the report of the device is about the version it was asked for before
    [Fact]
    public async Task ReportOfADeviceDoesNotOverwriteANewerDecisionOfTheUser()
    {
        await using var module = await SqlModule.CreateAsync(sqlServer, ModuleSchema.Plugins);
        var server = PluginsData.DefaultServer();
        var plugin = PluginsData.Plugin(server);
        var firstReleaseId = plugin.CurrentReleaseId;
        var subscriber = PluginsData.Subscriber();
        var saved = PluginInstallation.Create(subscriber, plugin);
        plugin.UploadRelease(server, PluginsData.Contents('b'), Now);
        await module.AddAsync(server, plugin, subscriber, saved);

        var refused = await module.RaceAsync(
            async services => (await GetInstallationAsync(services)).ChangeTarget(plugin, plugin.CurrentReleaseId, plugin.GetDocumentationFor(plugin.CurrentReleaseId).Id),
            async services => (await GetInstallationAsync(services)).ReportFailure(firstReleaseId, "no space left"));

        Assert.IsType<ConcurrencyConflictException>(refused);
        var installation = await module.ReadAsync(GetInstallationAsync);
        Assert.Equal((plugin.CurrentReleaseId, null), (installation.TargetReleaseId, installation.FailureReason));

        Task<PluginInstallation> GetInstallationAsync(IServiceProvider services) =>
            services.GetRequiredService<IPluginInstallationRepository>().GetByIdAsync(saved.Id);
    }
}
