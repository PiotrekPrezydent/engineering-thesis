using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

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

    private static async Task<Guid> RegisterServerAsync(TestHost host, Account owner)
    {
        var server = await owner.Panel.CreateAsync<CreatedResponse>(StorageServerRoutes.StorageServers,
            new RegisterStorageServerRequest("Scanned", MemoryFileStorage.TypeName, Url, null));
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        return server.Id;
    }
}
