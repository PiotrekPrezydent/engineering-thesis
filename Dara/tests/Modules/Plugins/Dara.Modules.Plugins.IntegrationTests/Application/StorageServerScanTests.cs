using System.Security.Cryptography;
using System.Text;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServerScan;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// plugin files the owner of a server put there past Dara become plugins of the owner
public class StorageServerScanTests
{
    private const string Url = "http://files.example.test/bucket";

    // two scans in a row, which a real host lets happen a minute apart
    private static readonly Dictionary<string, string?> WithoutCooldown = new() { ["Modules:Plugins:StorageServerScanCooldown"] = "00:00:00" };

    private static readonly byte[] Lamp = Scenario.Plugin(members: "public class Lamp { public void Dim(int level) { } }");
    private static readonly byte[] NextLamp = Scenario.Plugin("2.0.0", "public class Lamp { public void Dim(int level) { } }");
    private static readonly byte[] Radio = Scenario.Plugin(members: "public class Radio { public void Play() { } }");
    private static readonly byte[] Door = Scenario.Plugin(members: "public class Door { public void Open() { } }");

    // notepad and visual studio save the documentation with a mark of the encoding
    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF")]
    public async Task FileOfANewServerBecomesAPluginOfItsOwner(string byteOrderMark)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        host.Files.Put(Url, "home/lamp.dll", Lamp);
        host.Files.Put(Url, "home/lamp.documentation.json", Encoding.UTF8.GetBytes(byteOrderMark + """
            { "methods": [{ "methodKey": "Lamp.Dim", "description": "Dims the lamp", "parameters": [
                { "parameterName": "level", "description": "How bright", "isConfigurable": true, "isHidden": true }] }] }
            """));

        var (owner, serverId) = await RegisterAsync(host);

        var plugin = Assert.Single(await GetPluginsAsync(host, serverId));
        Assert.Equal(("lamp", owner, serverId), (plugin.Name, plugin.OwnerId, plugin.ServerId));
        var dim = Assert.Single(plugin.Methods);
        Assert.Equal(("Lamp.Dim", "Dims the lamp"), (dim.MethodKey, dim.Description));
        var level = Assert.Single(dim.Parameters);
        Assert.Equal(("How bright", true, true), (level.Description, level.IsConfigurable, level.IsHidden));

        // the owner may replace the file at any time, so Dara has a copy
        Assert.Equal(["home/lamp.dll", "home/lamp.documentation.json", $"users/{owner}/{plugin.Id}/{plugin.CurrentReleaseId}.dll"], host.Files.KeysOf(Url));
    }

    [Fact]
    public async Task OtherFilesAndUploadsOfAccountsAreLeftAlone()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.Put(Url, "radio.txt", Radio);
        host.Files.Put(Url, $"users/{Guid.NewGuid()}/{Guid.NewGuid()}/{Guid.NewGuid()}.dll", Door);

        var (_, serverId) = await RegisterAsync(host);

        Assert.Equal(["lamp"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    [Fact]
    public async Task ReplacedFileIsTheNextReleaseOfItsPlugin()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "Lamp.dll", Lamp);
        var (_, serverId) = await RegisterAsync(host);
        var first = Assert.Single(await GetPluginsAsync(host, serverId));

        host.Files.Remove(Url, "Lamp.dll");
        host.Files.Put(Url, "lamp.dll", NextLamp);
        await ScanAsync(host, serverId);

        var plugin = Assert.Single(await GetPluginsAsync(host, serverId));
        Assert.Equal((first.Id, "Lamp", 2), (plugin.Id, plugin.Name, plugin.Releases.Count));
        Assert.NotEqual(first.CurrentReleaseId, plugin.CurrentReleaseId);
    }

    [Fact]
    public async Task FileOfARemovedPluginDoesNotBringItBack()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", Lamp);
        var (_, serverId) = await RegisterAsync(host);
        var lamp = Assert.Single(await GetPluginsAsync(host, serverId));
        await host.ExecuteAsync(new RemovePluginCommand(lamp.Id));
        await host.WaitForEmptyQueuesAsync();

        host.Files.Put(Url, "radio.dll", Radio);
        await ScanAsync(host, serverId);

        Assert.Equal([("lamp", true), ("radio", false)], (await GetPluginsAsync(host, serverId)).Select(p => (p.Name, p.IsRemoved)));
    }

    [Fact]
    public async Task UnreadableFileDoesNotStopTheOthers()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        host.Files.Put(Url, "broken.dll", [1, 2, 3]);
        host.Files.Put(Url, "door.dll", Door);
        // it may hide a limit of the device from the model, so the file is not used without it
        host.Files.Put(Url, "door.documentation.json", Encoding.UTF8.GetBytes("""{ "methods": [{ "methodKey": "Door.Open" }] }"""));
        host.Files.Put(Url, "radio.dll", Radio);

        var (_, serverId) = await RegisterAsync(host);

        Assert.Equal(["radio"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    [Fact]
    public async Task OneScanTakesALimitedNumberOfFiles()
    {
        var settings = new Dictionary<string, string?>(WithoutCooldown) { ["Modules:Plugins:MaxImportsPerScan"] = "2" };
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, settings);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.Put(Url, "radio.dll", Radio);
        host.Files.Put(Url, "door.dll", Door);

        var (_, serverId) = await RegisterAsync(host);
        Assert.Equal(2, (await GetPluginsAsync(host, serverId)).Count);

        await ScanAsync(host, serverId);
        Assert.Equal(["door", "lamp", "radio"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    [Fact]
    public async Task FileThatCannotBeAPluginIsShownWithAReasonAndReadOnce()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "broken.dll", [1, 2, 3]);
        var (_, serverId) = await RegisterAsync(host);

        await ScanAsync(host, serverId);

        var refused = Assert.Single((await GetScanAsync(host, serverId)).RefusedFiles);
        Assert.Equal("broken.dll", refused.FileKey);
        Assert.NotEmpty(refused.Reason);
        Assert.Single(host.Files.Opened, $"{Url}/broken.dll");
    }

    [Fact]
    public async Task RefusedFileIsTriedAgainWhenItChanges()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", [1, 2, 3]);
        var (_, serverId) = await RegisterAsync(host);

        host.Files.Put(Url, "lamp.dll", Lamp);
        await ScanAsync(host, serverId);

        Assert.Equal(["lamp"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
        Assert.Empty((await GetScanAsync(host, serverId)).RefusedFiles);
    }

    // the owner repairs only the documentation, the plugin next to it was good all the time
    [Fact]
    public async Task RefusedFileIsTriedAgainWhenOnlyItsDocumentationChanges()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.Put(Url, "lamp.documentation.json", "{ }"u8.ToArray());
        var (_, serverId) = await RegisterAsync(host);
        Assert.Empty(await GetPluginsAsync(host, serverId));

        host.Files.Put(Url, "lamp.documentation.json", """{ "methods": [] }"""u8.ToArray());
        await ScanAsync(host, serverId);

        Assert.Equal(["lamp"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
        Assert.Empty((await GetScanAsync(host, serverId)).RefusedFiles);
    }

    // the owner of the server sees the reason, so it names what to change and nothing from inside Dara
    [Theory]
    [InlineData("""{ "methods": [null] }""", "The documentation file next to it has a wrong format")]
    [InlineData("""{ "methods": [{ "methodKey": "Lamp.Dim", "description": "", "parameters": [null] }] }""", "The documentation file next to it has a wrong format")]
    [InlineData("""{ "methods": [{ "methodKey": "Lamp.Off", "description": "", "parameters": [] }] }""", "Lamp.Off")]
    public async Task FileWithBadDocumentationIsRefusedWithAReason(string documentation, string reason)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.Put(Url, "lamp.documentation.json", Encoding.UTF8.GetBytes(documentation));

        var (_, serverId) = await RegisterAsync(host);

        Assert.Contains(reason, Assert.Single((await GetScanAsync(host, serverId)).RefusedFiles).Reason);
        Assert.Empty(await GetPluginsAsync(host, serverId));
    }

    [Theory]
    [InlineData(true, "The file or its documentation is too large")]
    [InlineData(false, "The server takes no copy of a file this large")]
    public async Task FileThatIsTooLargeIsRefusedWithAReason(bool forDara, string reason)
    {
        var settings = new Dictionary<string, string?> { ["Modules:Plugins:MaxFileBytes"] = $"{(forDara ? Lamp.Length - 1 : Lamp.Length)}" };
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, settings);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.MaxUploadBytes = Lamp.Length - 1;

        var (_, serverId) = await RegisterAsync(host);

        Assert.Equal(reason, Assert.Single((await GetScanAsync(host, serverId)).RefusedFiles).Reason);
    }

    [Fact]
    public async Task RefusedFileThatIsGoneIsNotShownAnyMore()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "broken.dll", [1, 2, 3]);
        var (_, serverId) = await RegisterAsync(host);

        host.Files.Remove(Url, "broken.dll");
        await ScanAsync(host, serverId);

        Assert.Empty((await GetScanAsync(host, serverId)).RefusedFiles);
    }

    // the first scan takes only bad files
    [Fact]
    public async Task ManyBadFilesDoNotKeepAGoodOneOut()
    {
        var settings = new Dictionary<string, string?>(WithoutCooldown) { ["Modules:Plugins:MaxImportsPerScan"] = "2" };
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, settings);
        foreach (var number in new byte[] { 1, 2, 3 })
            host.Files.Put(Url, $"broken-{number}.dll", [number]);
        host.Files.Put(Url, "radio.dll", Radio);

        var (_, serverId) = await RegisterAsync(host);
        await ScanAsync(host, serverId);

        Assert.Equal(["radio"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    // it may be a good plugin, so it is not refused
    [Fact]
    public async Task FileTheServerCannotGiveNowWaitsForTheNextScan()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.UnavailableFile = $"{Url}/lamp.dll";

        var (_, serverId) = await RegisterAsync(host);
        var scan = await GetScanAsync(host, serverId);
        Assert.Empty(scan.RefusedFiles);
        Assert.Equal(1, scan.WaitingFileCount);

        host.Files.UnavailableFile = null;
        await ScanAsync(host, serverId);
        Assert.Equal(["lamp"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    [Fact]
    public async Task FileTheServerNeverGivesDoesNotKeepTheNextOneOut()
    {
        var settings = new Dictionary<string, string?>(WithoutCooldown) { ["Modules:Plugins:MaxImportsPerScan"] = "1" };
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, settings);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.Put(Url, "radio.dll", Radio);
        host.Files.UnavailableFile = $"{Url}/lamp.dll";

        var (_, serverId) = await RegisterAsync(host);
        await ScanAsync(host, serverId);

        Assert.Equal(["radio"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    // a device downloads the copy, so a plugin without it could not be installed
    [Fact]
    public async Task PluginWhoseFileCannotBeCopiedIsNotAddedUntilItCan()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.RefusesUploads = true;

        var (_, serverId) = await RegisterAsync(host);
        Assert.Empty(await GetPluginsAsync(host, serverId));
        Assert.Equal(1, (await GetScanAsync(host, serverId)).WaitingFileCount);

        host.Files.RefusesUploads = false;
        await ScanAsync(host, serverId);
        Assert.Equal(["lamp"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    [Fact]
    public async Task ReleaseWhoseFileCannotBeCopiedLeavesThePluginAsItWas()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", Lamp);
        var (_, serverId) = await RegisterAsync(host);
        var before = Assert.Single(await GetPluginsAsync(host, serverId));

        host.Files.Put(Url, "lamp.dll", NextLamp);
        host.Files.RefusesUploads = true;
        await ScanAsync(host, serverId);

        var after = Assert.Single(await GetPluginsAsync(host, serverId));
        Assert.Equal((before.CurrentReleaseId, 1), (after.CurrentReleaseId, after.Releases.Count));
    }

    [Fact]
    public async Task ResultTellsWhatTheLastScanDid()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", Lamp);
        var (_, serverId) = await RegisterAsync(host);

        host.Files.Put(Url, "lamp.dll", NextLamp);
        host.Files.Put(Url, "radio.dll", Radio);
        host.Files.Put(Url, "door.dll", Door);
        await ScanAsync(host, serverId);

        var scan = await GetScanAsync(host, serverId);
        Assert.Equal((2, 1, 0), (scan.AddedPluginCount, scan.UpdatedPluginCount, scan.WaitingFileCount));
        Assert.NotNull(scan.EndedAt);
        Assert.Null(scan.FailureReason);
    }

    [Theory]
    [InlineData("http://moved.example.test/bucket", null)]
    [InlineData(null, """{ "apiKey": "not-a-real-key" }""")]
    public async Task ChangedConnectionIsScannedAtOnce(string? url, string? authConfig)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, serverId) = await RegisterAsync(host);
        host.Files.Put(url ?? Url, "lamp.dll", Lamp);

        await host.ExecuteAsync(new ChangeStorageServerCommand(serverId, null, url, authConfig));
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal(["lamp"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    [Fact]
    public async Task ScanSoonAfterTheLastOneIsRefused()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, serverId) = await RegisterAsync(host);

        await BusinessRuleAssert.AssertBrokenAsync<StorageServerMustNotBeScannedRecentlyRule>(
            () => host.ExecuteAsync(new RequestStorageServerScanCommand(serverId)));

        // a new name is no reason to ask the server again either
        await host.ExecuteAsync(new ChangeStorageServerCommand(serverId, "Archive", null, null));
        await host.WaitForEmptyQueuesAsync();
        Assert.Single(host.Files.Listed, Url);
    }

    [Fact]
    public async Task ServerThatDidNotAnswerIsScannedWithTheNextRequest()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown);
        host.Files.Put(Url, "lamp.dll", Lamp);
        host.Files.IsDown = true;
        var (_, serverId) = await RegisterAsync(host);
        Assert.Empty(await GetPluginsAsync(host, serverId));
        Assert.NotNull((await GetScanAsync(host, serverId)).FailureReason);

        host.Files.IsDown = false;
        await ScanAsync(host, serverId);

        Assert.Null((await GetScanAsync(host, serverId)).FailureReason);
        Assert.Equal(["lamp"], (await GetPluginsAsync(host, serverId)).Select(p => p.Name));
    }

    // the key of the host was changed without the old one
    [Fact]
    public async Task ServerWhoseCredentialsCannotBeReadIsScannedOnceItGetsNewOnes()
    {
        const string credentials = """{ "apiKey": "not-a-real-key" }""";
        FileStorageServer server;
        var otherKey = new Dictionary<string, string?> { ["Modules:Groups:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) };
        await using (var before = await PluginsModuleHost.StartAsync(Scenario.Token, otherKey))
        {
            var id = new FileStorageServerId(await before.ExecuteAsync<RegisterStorageServerCommand, Guid>(
                new RegisterStorageServerCommand(Guid.NewGuid(), "Files", InMemoryFileStorageHandler.TypeName, Url, credentials)));
            await before.WaitForEmptyQueuesAsync();
            server = await before.ReadAsync(read => read.Query<FileStorageServer>().SingleAsync(s => s.Id == id, Scenario.Token));
        }

        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, WithoutCooldown, prepare: h => h.AddServerAsync(server));
        host.Files.Put(Url, "lamp.dll", Lamp);
        await ScanAsync(host, server.Id.Value);
        Assert.NotNull((await GetScanAsync(host, server.Id.Value)).FailureReason);
        Assert.DoesNotContain(Url, host.Files.Listed);

        await host.ExecuteAsync(new ChangeStorageServerCommand(server.Id.Value, null, null, credentials));
        await host.WaitForEmptyQueuesAsync();

        Assert.Null((await GetScanAsync(host, server.Id.Value)).FailureReason);
        Assert.Equal(["lamp"], (await GetPluginsAsync(host, server.Id.Value)).Select(p => p.Name));
    }

    [Fact]
    public async Task OnlyTheDefaultServerIsScannedInTheBackground()
    {
        var settings = new Dictionary<string, string?>(WithoutCooldown) { ["Modules:Plugins:StorageServerScanInterval"] = "00:00:00.020" };
        var other = FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), new UserId(Guid.NewGuid()), "Files", InMemoryFileStorageHandler.TypeName, Url, null);
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, settings, prepare: h => h.AddServerAsync(other));
        var defaultServer = host.DefaultServer;
        host.Files.Put(Url, "radio.dll", Radio);
        await Eventually.WaitUntilAsync(() => host.Files.Listed.Count >= 2, "two scans of the default server");

        // a file that comes later is found by one of the next scans
        host.Files.Put(defaultServer.Url, "lamp.dll", Lamp);
        await Eventually.WaitUntilAsync(async () => (await GetPluginsAsync(host, defaultServer.Id.Value)).Count == 1, "the plugin of the default server");

        Assert.Equal(defaultServer.OwnerId.Value, (await GetPluginsAsync(host, defaultServer.Id.Value)).Single().OwnerId);
        Assert.All(host.Files.Listed, url => Assert.Equal(defaultServer.Url, url));
    }

    private static async Task<(Guid Owner, Guid ServerId)> RegisterAsync(PluginsModuleHost host)
    {
        var owner = Guid.NewGuid();
        var serverId = await host.ExecuteAsync<RegisterStorageServerCommand, Guid>(
            new RegisterStorageServerCommand(owner, "Files", InMemoryFileStorageHandler.TypeName, Url, null));
        await host.WaitForEmptyQueuesAsync();
        return (owner, serverId);
    }

    private static async Task ScanAsync(PluginsModuleHost host, Guid serverId)
    {
        await host.ExecuteAsync(new RequestStorageServerScanCommand(serverId));
        await host.WaitForEmptyQueuesAsync();
    }

    private static async Task<StorageServerScanDto> GetScanAsync(PluginsModuleHost host, Guid serverId)
    {
        return (await host.QueryAsync<GetStorageServerScanQuery, StorageServerScanDto?>(new GetStorageServerScanQuery(serverId)))!;
    }

    // also the removed ones, by name
    private static async Task<List<PluginDetailsDto>> GetPluginsAsync(PluginsModuleHost host, Guid serverId)
    {
        var plugins = new List<PluginDetailsDto>();
        foreach (var id in await Scenario.GetPluginIdsAsync(host, serverId))
            plugins.Add(await Scenario.GetPluginAsync(host, id));

        return plugins.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
