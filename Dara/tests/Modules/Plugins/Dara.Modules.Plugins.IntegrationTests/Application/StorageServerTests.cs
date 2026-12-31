using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RemoveStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServers;
using Dara.Modules.Plugins.Application.Plugins.Commands.AddPlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// an account keeps its plugins on servers of its own next to the default one
public class StorageServerTests
{
    private const string Url = "http://files.example.test/bucket";
    private const string Key = """{ "apiKey": "not-a-real-key" }""";

    [Fact]
    public async Task RegisteredServerIsReadWithoutItsKey()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var owner = Guid.NewGuid();

        var serverId = await RegisterAsync(host, owner);

        var expected = new StorageServerDto(serverId, "Files", InMemoryFileStorageHandler.TypeName, Url, false, owner, 0, HasAuthConfig: true);
        Assert.Equal(expected, await GetAsync(host, serverId));
        // everybody sees the default one
        Assert.Equal([serverId, host.DefaultServer.Id.Value], await ListAsync(host, serverId));
    }

    [Fact]
    public async Task ServerOfAnUnknownTypeIsRefused()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);

        await Assert.ThrowsAsync<UnknownFileStorageTypeException>(() => host.ExecuteAsync<RegisterStorageServerCommand, Guid>(
            new RegisterStorageServerCommand(Guid.NewGuid(), "Files", "ftp", Url, null)));

        await AssertOnlyTheDefaultServerAsync(host);
    }

    [Fact]
    public async Task OnlyTheGivenFieldsOfAServerChange()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var serverId = await RegisterAsync(host, Guid.NewGuid());
        var before = await GetAsync(host, serverId);

        await host.ExecuteAsync(new ChangeStorageServerCommand(serverId, "Archive", null, null));
        Assert.Equal(before! with { Name = "Archive" }, await GetAsync(host, serverId));

        await host.ExecuteAsync(new ChangeStorageServerCommand(serverId, null, "http://other.example.test/bucket", null));
        Assert.Equal(before with { Name = "Archive", Url = "http://other.example.test/bucket" }, await GetAsync(host, serverId));

        await host.ExecuteAsync(new ChangeStorageServerCommand(serverId, null, null, "{}"));
        Assert.Equal(before with { Name = "Archive", Url = "http://other.example.test/bucket", HasAuthConfig = false }, await GetAsync(host, serverId));
    }

    [Fact]
    public async Task ServerIsAskedWithItsOwnKey()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var serverId = await RegisterAsync(host, Guid.NewGuid());
        await host.WaitForEmptyQueuesAsync();

        await host.ExecuteAsync(new ChangeStorageServerCommand(serverId, null, null, """{ "apiKey": "another-key" }"""));
        await host.WaitForEmptyQueuesAsync();

        var ofServer = host.Files.Listed.Zip(host.Files.Credentials).Where(c => c.First == Url).Select(c => c.Second).ToList();
        Assert.Equal(2, ofServer.Count);
        Assert.Contains("not-a-real-key", ofServer[0]);
        Assert.Contains("another-key", ofServer[1]);
    }

    [Fact]
    public async Task ServerWithAPluginIsRemovedOnlyAfterThePlugin()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var owner = Guid.NewGuid();
        var serverId = await RegisterAsync(host, owner);
        var pluginId = await host.ExecuteAsync<AddPluginCommand, Guid>(new AddPluginCommand(serverId, owner, "Tools", null, Scenario.Plugin(), null));

        await BusinessRuleAssert.AssertBrokenAsync<ServerWithPluginsCannotBeRemovedRule>(() => host.ExecuteAsync(new RemoveStorageServerCommand(serverId)));
        Assert.Equal(1, (await GetAsync(host, serverId))!.LivePluginCount);

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));
        await host.ExecuteAsync(new RemoveStorageServerCommand(serverId));

        Assert.Null(await GetAsync(host, serverId));
        Assert.Equal([host.DefaultServer.Id.Value], await ListAsync(host, serverId));
    }

    [Fact]
    public async Task DefaultServerCannotBeRemoved()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        // the scan of the start changes the server too
        await host.WaitForEmptyQueuesAsync();

        await BusinessRuleAssert.AssertBrokenAsync<DefaultServerCannotBeRemovedRule>(
            () => host.ExecuteAsync(new RemoveStorageServerCommand(host.DefaultServer.Id.Value)));

        await AssertOnlyTheDefaultServerAsync(host);
    }

    private static Task<Guid> RegisterAsync(PluginsModuleHost host, Guid owner)
    {
        return host.ExecuteAsync<RegisterStorageServerCommand, Guid>(
            new RegisterStorageServerCommand(owner, "Files", InMemoryFileStorageHandler.TypeName, Url, Key));
    }

    private static Task<StorageServerDto?> GetAsync(PluginsModuleHost host, Guid serverId)
    {
        return host.QueryAsync<GetStorageServerQuery, StorageServerDto?>(new GetStorageServerQuery(serverId));
    }

    private static async Task<IEnumerable<Guid>> ListAsync(PluginsModuleHost host, params Guid[] ids)
    {
        return (await host.QueryAsync<GetStorageServersQuery, List<StorageServerDto>>(new GetStorageServersQuery(ids))).Select(s => s.Id);
    }

    private static async Task AssertOnlyTheDefaultServerAsync(PluginsModuleHost host)
    {
        Assert.Equal([host.DefaultServer.Id.Value], await Scenario.GetServerIdsAsync(host));
        Assert.True((await GetAsync(host, host.DefaultServer.Id.Value))!.IsDefault);
    }
}
