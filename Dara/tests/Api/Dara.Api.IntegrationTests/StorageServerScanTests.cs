using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Contracts.Notifications;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Testing;

namespace Dara.Api.IntegrationTests;

// a scan reads somebody's server over the network, so only a request to scan starts it and never too often
public class StorageServerScanTests(World world)
{
    private const string Url = "http://scans.example.test";

    [Fact]
    public async Task ServerScannedAMomentAgoIsNotScannedAgain()
    {
        var owner = await world.Host.RegisterAccountAsync("scan-soon");
        // a new server is scanned at once
        var serverId = await RegisterServerAsync(world.Host, owner);

        (await owner.Panel.PostAsync(StorageServerRoutes.Scan(serverId))).ShouldBe(409, "storage_server_scanned_recently");
    }

    [Fact]
    public async Task ReadingNeverScansTheServer()
    {
        // without the pause between two scans, which would hide a scan started by a read
        await using var host = await TestHost.StartAsync(TestContext.Current.CancellationToken,
            changes: new Dictionary<string, string> { ["Modules:Plugins:StorageServerScanCooldown"] = "00:00:00" });
        var owner = await host.RegisterAccountAsync("scan-owner");
        var serverId = await RegisterServerAsync(host, owner);
        host.Modules.Files.Put(Url, "Randomizer.dll", SamplePlugin.File);

        string[] reads =
        [
            StorageServerRoutes.StorageServers, StorageServerRoutes.StorageServer(serverId), PluginRoutes.Plugins(),
            PluginRoutes.Plugins(serverId), PluginRoutes.Plugins(installable: true)
        ];
        foreach (var path in reads)
            (await owner.Panel.GetAsync(path)).ShouldBe(200);
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        Assert.Empty(await PluginsAsync());

        (await owner.Panel.PostAsync(StorageServerRoutes.Scan(serverId))).ShouldBe(202);
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Randomizer", Assert.Single(await PluginsAsync()).Name);

        async Task<IReadOnlyList<PluginSummaryResponse>> PluginsAsync() =>
            (await owner.Panel.GetAsync<ListResponse<PluginSummaryResponse>>(PluginRoutes.Plugins(serverId))).Items;
    }

    // a scan runs in the background, so the panel of the owner waits for this signal to show the result
    [Fact]
    public async Task OwnerHearsTheEndOfAScanAndAReaderDoesNot()
    {
        var owner = await world.Host.RegisterAccountAsync("scan-signal-owner");
        var reader = await world.Host.RegisterAccountAsync("scan-signal-reader");
        await using var ownerOnline = await HubListener.ConnectAsync(owner.Panel);
        await using var readerOnline = await HubListener.ConnectAsync(reader.Panel);

        var serverId = await RegisterServerAsync(world.Host, owner);
        (await owner.Panel.PostAsync(AuthorizationRoutes.Relations, new GrantRelationRequest("storage_server", serverId, "reader", "user", reader.Id))).ShouldBe(204);
        await ownerOnline.WaitForAsync(new StorageServerScanEndedNotification(serverId));
        Assert.NotNull((await owner.Panel.GetAsync<StorageServerScanResponse>(StorageServerRoutes.Scan(serverId))).EndedAt);

        // a new address is scanned at once, now the reader is there
        world.Host.Modules.Files.Put("http://moved.example.test", "Randomizer.dll", SamplePlugin.File);
        (await owner.Panel.PatchAsync(StorageServerRoutes.StorageServer(serverId), new ChangeStorageServerRequest(null, "http://moved.example.test", null))).ShouldBe(204);
        await Eventually.WaitUntilAsync(() => ownerOnline.Signals.OfType<StorageServerScanEndedNotification>().Count() == 2, "the end of the second scan");

        // signals keep their order, so a later one of its own ends the wait of the reader
        var last = await reader.Panel.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Last"));
        await readerOnline.WaitForAsync(new GroupCreatedNotification(last.GroupId, "Last"));
        Assert.DoesNotContain(readerOnline.Signals, s => s is StorageServerScanEndedNotification);
    }

    private static async Task<Guid> RegisterServerAsync(TestHost host, Account owner)
    {
        var server = await owner.Panel.CreateAsync<CreatedResponse>(StorageServerRoutes.StorageServers,
            new RegisterStorageServerRequest("Scanned", MemoryFileStorage.TypeName, Url, null));
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        return server.Id;
    }
}
