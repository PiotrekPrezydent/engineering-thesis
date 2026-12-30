using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RemoveStorageServer;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.UninstallPlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.ChangePlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// authorization builds the rights to servers, plugins and installations only from these relations, so the names are
// written out here and not taken from the module
public class PublishedRelationsTests
{
    [Fact]
    public async Task ServerBelongsToTheAccountThatRegisteredItUntilItIsRemoved()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var published = await RecordAsync(host);
        var owner = Guid.NewGuid();

        var serverId = await host.ExecuteAsync<RegisterStorageServerCommand, Guid>(
            new RegisterStorageServerCommand(owner, "Files", InMemoryFileStorageHandler.TypeName, "http://files.example.test/bucket", null));
        Assert.Equal([new RelationChange(RelationChangeKind.Add, "storage_server", serverId, "owner", "user", owner)], await ReadAsync(host, published));

        await host.ExecuteAsync(new RemoveStorageServerCommand(serverId));
        Assert.Equal(new RelationChange(RelationChangeKind.RemoveObject, "storage_server", serverId), (await ReadAsync(host, published)).Last());
        Assert.Equal(2, (await ReadAsync(host, published)).Count);
    }

    [Fact]
    public async Task PluginBelongsToItsOwnerAndItsServerUntilItIsRemoved()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var published = await RecordAsync(host);
        var owner = Guid.NewGuid();

        var pluginId = await Scenario.AddPluginAsync(host, owner, "Tools", Scenario.Plugin());
        RelationChange[] added =
        [
            new(RelationChangeKind.Add, "plugin", pluginId, "owner", "user", owner),
            new(RelationChangeKind.Add, "plugin", pluginId, "parent", "storage_server", host.DefaultServer.Id.Value)
        ];
        Assert.Equivalent(added, await ReadAsync(host, published), strict: true);

        // a new name and a new release change no rights
        await host.ExecuteAsync(new ChangePluginCommand(pluginId, "Workshop", null));
        await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("2.0.0"));
        Assert.Equal(2, (await ReadAsync(host, published)).Count);

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));
        Assert.Equal([new RelationChange(RelationChangeKind.RemoveObject, "plugin", pluginId)], (await ReadAsync(host, published)).Skip(2));
    }

    [Fact]
    public async Task InstallationBelongsToItsDeviceUntilItIsRemoved()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Tools", Scenario.Plugin());
        var published = await RecordAsync(host);

        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);
        Assert.Equal([new RelationChange(RelationChangeKind.Add, "plugin_installation", installationId, "subscriber", "subscriber", clientId)],
            await ReadAsync(host, published));

        await host.ExecuteAsync(new UninstallPluginCommand(installationId, clientId));
        Assert.Equal([new RelationChange(RelationChangeKind.RemoveObject, "plugin_installation", installationId)], (await ReadAsync(host, published)).Skip(1));
    }

    [Fact]
    public async Task RemovedPluginTakesTheRightsToItsInstallationsAway()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        var published = await RecordAsync(host);

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));

        RelationChange[] removed = [new(RelationChangeKind.RemoveObject, "plugin", pluginId), new(RelationChangeKind.RemoveObject, "plugin_installation", installationId)];
        Assert.Equivalent(removed, await ReadAsync(host, published), strict: true);
    }

    // only what happens from now on
    private static async Task<PublishedEvents> RecordAsync(PluginsModuleHost host)
    {
        await host.WaitForEmptyQueuesAsync();
        return new PublishedEvents().Record<RelationTuplesChangedIntegrationEvent>(host.EventBus);
    }

    private static async Task<List<RelationChange>> ReadAsync(PluginsModuleHost host, PublishedEvents published)
    {
        await host.WaitForEmptyQueuesAsync();
        return published.Of<RelationTuplesChangedIntegrationEvent>().SelectMany(e => e.Changes).ToList();
    }
}
