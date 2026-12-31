using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.BuildingBlocks.Infrastructure.Outbound;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServer;
using Dara.Modules.Plugins.Application.Plugins.Commands.AddPlugin;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.Files;
using Dara.Modules.Plugins.IntegrationTests.Application;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests;

// an account chooses the address of its file server and Dara sends requests there, so without the operator's word it must
// lead to the public internet and never into the network of the host. The proxy of the process is common to all tests, so
// nothing runs next to these
[Collection(nameof(OutboundAddressTests))]
[CollectionDefinition(nameof(OutboundAddressTests), DisableParallelization = true)]
public class OutboundAddressTests
{
    private const string Type = DaraStorageFileStorageHandler.TypeName;

    // every range from both sides, an address of a range is refused and the one next to it is not
    [Theory]
    [InlineData("0.0.0.0", false)]
    [InlineData("0.255.255.255", false)]
    [InlineData("1.0.0.0", true)]
    [InlineData("9.255.255.255", true)]
    [InlineData("10.0.0.0", false)]
    [InlineData("10.255.255.255", false)]
    [InlineData("11.0.0.0", true)]
    [InlineData("100.63.255.255", true)]
    [InlineData("100.64.0.0", false)]
    [InlineData("100.127.255.255", false)]
    [InlineData("100.128.0.0", true)]
    [InlineData("126.255.255.255", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("127.255.255.255", false)]
    [InlineData("128.0.0.0", true)]
    [InlineData("168.63.129.15", true)]
    [InlineData("168.63.129.16", false)]
    [InlineData("168.63.129.17", true)]
    [InlineData("169.253.255.255", true)]
    [InlineData("169.254.169.254", false)]
    [InlineData("169.255.0.0", true)]
    [InlineData("172.15.255.255", true)]
    [InlineData("172.16.0.0", false)]
    [InlineData("172.31.255.255", false)]
    [InlineData("172.32.0.1", true)]
    [InlineData("192.0.0.1", false)]
    [InlineData("192.0.1.0", true)]
    [InlineData("192.0.2.1", false)]
    [InlineData("192.0.3.0", true)]
    [InlineData("192.88.99.1", false)]
    [InlineData("192.88.100.0", true)]
    [InlineData("192.167.255.255", true)]
    [InlineData("192.168.0.0", false)]
    [InlineData("192.168.255.255", false)]
    [InlineData("192.169.0.0", true)]
    [InlineData("198.17.255.255", true)]
    [InlineData("198.18.0.0", false)]
    [InlineData("198.19.255.255", false)]
    [InlineData("198.20.0.0", true)]
    [InlineData("198.51.100.1", false)]
    [InlineData("198.51.101.0", true)]
    [InlineData("203.0.113.1", false)]
    [InlineData("203.0.114.0", true)]
    [InlineData("223.255.255.255", true)]
    [InlineData("224.0.0.0", false)]
    [InlineData("239.255.255.255", false)]
    [InlineData("240.0.0.0", false)]
    [InlineData("255.255.255.255", false)]
    [InlineData("[::]", false)]
    [InlineData("[::1]", false)]
    [InlineData("[64:ff9b::a00:1]", false)]
    [InlineData("[1fff:ffff::1]", false)]
    [InlineData("[2001::1]", false)]
    [InlineData("[2001:1ff:ffff::1]", false)]
    [InlineData("[2001:200::1]", true)]
    [InlineData("[2001:db7:ffff::1]", true)]
    [InlineData("[2001:db8::1]", false)]
    [InlineData("[2001:db9::1]", true)]
    [InlineData("[2002:a00:1::1]", false)]
    [InlineData("[2003::1]", true)]
    [InlineData("[2606:4700::1111]", true)]
    [InlineData("[3fff:fff::1]", false)]
    [InlineData("[3fff:1000::1]", true)]
    [InlineData("[4000::1]", false)]
    [InlineData("[fc00::1]", false)]
    [InlineData("[fe80::1]", false)]
    [InlineData("[ff02::1]", false)]
    // an ipv4 address inside an ipv6 one counts as itself
    [InlineData("[::ffff:127.0.0.1]", false)]
    [InlineData("[::ffff:10.0.0.1]", false)]
    [InlineData("[::ffff:8.8.8.8]", true)]
    // other spellings of 127.0.0.1
    [InlineData("2130706433", false)]
    [InlineData("0x7f.1", false)]
    [InlineData("127.1", false)]
    [InlineData("localhost", false)]
    [InlineData("LOCALHOST.", false)]
    [InlineData("files.localhost", false)]
    [InlineData("files.example.test", true)]
    public async Task ServerIsRegisteredOnlyAtAPublicAddress(string host, bool isPublic)
    {
        await using var module = await PluginsModuleHost.StartAsync(Scenario.Token);

        await AssertRegistrationAsync(module, $"http://{host}/bucket", isPublic);
    }

    [Fact]
    public async Task ServerDoesNotMoveToAPrivateAddress()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var serverId = await RegisterAsync(host, "http://files.example.test/bucket", InMemoryFileStorageHandler.TypeName);

        await Assert.ThrowsAsync<OutboundAddressRefusedException>(
            () => host.ExecuteAsync(new ChangeStorageServerCommand(serverId, "Moved", "http://10.0.0.1/bucket", null)));

        var server = await host.QueryAsync<GetStorageServerQuery, StorageServerDto?>(new GetStorageServerQuery(serverId));
        Assert.Equal(("Files", "http://files.example.test/bucket"), (server!.Name, server.Url));
    }

    // the operator opens one port of one host, however somebody writes its name
    [Theory]
    [InlineData("nas.localhost:5290", "http://nas.localhost:5290/bucket", true)]
    [InlineData("nas.localhost:5290", "http://NAS.LocalHost:5290/bucket", true)]
    [InlineData("NAS.localhost.:5290", "http://nas.localhost:5290/bucket", true)]
    [InlineData("nas.localhost:5290", "http://nas.localhost.:5290/bucket", true)]
    [InlineData("nas.localhost:5290", "http://nas.localhost:5291/bucket", false)]
    [InlineData("nas.localhost:5290", "http://nas.localhost/bucket", false)]
    [InlineData("nas.localhost:5290", "http://other.localhost:5290/bucket", false)]
    [InlineData("nas.localhost:5290", "http://a.nas.localhost:5290/bucket", false)]
    [InlineData("10.0.0.1:80", "http://10.0.0.1/bucket", true)]
    [InlineData("10.0.0.1:443", "https://10.0.0.1/bucket", true)]
    [InlineData("10.0.0.1:80", "https://10.0.0.1/bucket", false)]
    [InlineData("10.0.0.1:80", "http://10.0.0.2/bucket", false)]
    [InlineData("[::1]:80", "http://[0:0:0:0:0:0:0:1]/bucket", true)]
    public async Task OperatorAllowsOneHostWithItsPort(string allowed, string url, bool isAllowed)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, Allow(allowed));

        await AssertRegistrationAsync(host, url, isAllowed);
    }

    [Theory]
    [InlineData("nas")]
    [InlineData("nas:")]
    [InlineData(":80")]
    [InlineData("nas:0")]
    [InlineData("nas:65536")]
    [InlineData("nas:port")]
    [InlineData("http://nas:80")]
    [InlineData("nas:80/bucket")]
    [InlineData("user@nas:80")]
    public async Task WrongEntryOfTheOperatorStopsTheStart(string entry)
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => PluginsModuleHost.StartAsync(Scenario.Token, Allow(entry)));

        // the operator looks for the key
        Assert.Contains("Modules:Plugins:Outbound:AllowedPrivateHosts:0", refused.Message);
    }

    // the address was public when it was saved and its name leads into this computer now
    [Fact]
    public async Task NameThatLeadsToThisComputerIsNotConnected()
    {
        await using var victim = new LoopbackServer(_ => LoopbackServer.Answer("200 OK"));
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, supportedStorage: true);
        var server = await AddServerAsync(host, $"http://localhost:{victim.Port}/bucket");

        var failed = await Assert.ThrowsAsync<FileStorageUnavailableException>(() => UploadAsync(host, server));

        Assert.Empty(victim.Requests);
        // the caller does not learn what was there
        Assert.Equal("The file storage server is unavailable", failed.Message);
    }

    [Fact]
    public async Task AllowedAddressIsConnected()
    {
        await using var storage = new LoopbackServer(_ => LoopbackServer.Answer("200 OK"));
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, Allow($"localhost:{storage.Port}"), supportedStorage: true);
        var server = await AddServerAsync(host, $"http://localhost:{storage.Port}/bucket");

        await UploadAsync(host, server);

        Assert.StartsWith("PUT /bucket/users/", Assert.Single(storage.Requests));
    }

    // otherwise a name with two addresses would pass with the public one and connect to the other
    [Fact]
    public void OnePrivateAddressRefusesTheWholeName()
    {
        var policy = new OutboundAddressPolicy(OutboundOptions.None);
        IPAddress[] publicOnes = [IPAddress.Parse("8.8.8.8"), IPAddress.Parse("2606:4700::1111")];
        var hidden = IPAddress.Parse("10.0.0.1");

        Assert.Null(policy.FindRefused("files.example.test", 80, publicOnes));
        Assert.Equal(hidden, policy.FindRefused("files.example.test", 80, [.. publicOnes, hidden]));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("::ffff:8.8.8.8")]
    public void PublicAddressOfTheServerItselfIsRefused(string address)
    {
        var policy = new OutboundAddressPolicy(OutboundOptions.None, () => [IPAddress.Parse("8.8.8.8")]);

        Assert.Equal(IPAddress.Parse(address), policy.FindRefused("files.example.test", 80, [IPAddress.Parse(address)]));
        Assert.Null(policy.FindRefused("files.example.test", 80, [IPAddress.Parse("8.8.4.4")]));
    }

    [Fact]
    public async Task RedirectIsNotFollowed()
    {
        await using var target = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", "[]"));
        await using var storage = new LoopbackServer(_ => LoopbackServer.Answer("302 Found", headers: $"Location: http://127.0.0.1:{target.Port}/\r\n"));
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, Allow($"127.0.0.1:{storage.Port}", $"127.0.0.1:{target.Port}"), supportedStorage: true);

        // the new server is scanned
        await RegisterAsync(host, $"http://127.0.0.1:{storage.Port}/bucket");
        await host.WaitForEmptyQueuesAsync();

        Assert.StartsWith("GET /bucket?", Assert.Single(storage.Requests));
        Assert.Empty(target.Requests);
    }

    // behind a proxy the check would see the address of the proxy and not of the server
    [Fact]
    public async Task ProxyOfTheComputerIsNotUsed()
    {
        await using var proxy = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", "[]"));
        await using var storage = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", "[]"));
        var before = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new WebProxy($"http://127.0.0.1:{proxy.Port}");
        try
        {
            await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, Allow($"127.0.0.1:{storage.Port}", $"127.0.0.1:{proxy.Port}"), supportedStorage: true);

            await RegisterAsync(host, $"http://127.0.0.1:{storage.Port}/bucket");
            await host.WaitForEmptyQueuesAsync();

            Assert.Empty(proxy.Requests);
            Assert.Single(storage.Requests);
        }
        finally
        {
            HttpClient.DefaultProxy = before;
        }
    }

    // a list is read whole into the memory
    [Theory]
    [InlineData(3 * 1024 * 1024, 1)]
    [InlineData(5 * 1024 * 1024, 0)]
    public async Task OnlyAListOfALimitedLengthIsRead(int length, int pluginCount)
    {
        var assembly = Scenario.Plugin();
        var hash = Convert.ToHexStringLower(SHA256.HashData(assembly));
        var list = JsonSerializer.Serialize(new[] { new { fileKey = "tools.dll", hash } }).PadRight(length);
        await using var storage = new LoopbackServer(request => request.Split(' ') switch
        {
            ["GET", "/bucket?skip=users%2F", _] => LoopbackServer.Answer("200 OK", list),
            ["GET", "/bucket/tools.dll", _] => [.. Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {assembly.Length}\r\nConnection: close\r\n\r\n"), .. assembly],
            ["PUT", _, _] => LoopbackServer.Answer("200 OK"),
            _ => LoopbackServer.Answer("404 Not Found")
        });
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, Allow($"127.0.0.1:{storage.Port}"), supportedStorage: true);

        var serverId = await RegisterAsync(host, $"http://127.0.0.1:{storage.Port}/bucket");
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal(pluginCount, (await Scenario.GetPluginIdsAsync(host, serverId)).Count);
    }

    private static Dictionary<string, string?> Allow(params string[] entries)
    {
        return entries.Index().ToDictionary(e => $"Modules:Plugins:Outbound:AllowedPrivateHosts:{e.Index}", e => (string?)e.Item);
    }

    private static Task<Guid> RegisterAsync(PluginsModuleHost host, string url, string type = Type)
    {
        return host.ExecuteAsync<RegisterStorageServerCommand, Guid>(new RegisterStorageServerCommand(Guid.NewGuid(), "Files", type, url, null));
    }

    private static async Task AssertRegistrationAsync(PluginsModuleHost host, string url, bool isAccepted)
    {
        var refused = await Record.ExceptionAsync(() => RegisterAsync(host, url, InMemoryFileStorageHandler.TypeName));

        if (isAccepted)
            Assert.Null(refused);
        else
            Assert.IsType<OutboundAddressRefusedException>(refused);

        // next to the default one
        Assert.Equal(isAccepted ? 2 : 1, (await Scenario.GetServerIdsAsync(host)).Count);
    }

    // past the check of a registration
    private static async Task<FileStorageServer> AddServerAsync(PluginsModuleHost host, string url)
    {
        var server = FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), new UserId(Guid.NewGuid()), "Files", Type, url, null);
        await host.AddServerAsync(server);
        return server;
    }

    private static Task<Guid> UploadAsync(PluginsModuleHost host, FileStorageServer server)
    {
        return host.ExecuteAsync<AddPluginCommand, Guid>(new AddPluginCommand(server.Id.Value, server.OwnerId.Value, "Tools", null, Scenario.Plugin(), null));
    }
}
