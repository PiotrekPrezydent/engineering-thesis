using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ImportServerFile;
using Dara.Modules.Plugins.Application.FileStorageServers.InternalCommands.ScanStorageServer;
using Dara.Modules.Plugins.Application.Plugins.Commands;
using Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// every time the module keeps or compares is the one of its clock, which only the test moves; the loops of the module do not run, so
// the test sends their commands itself
public class ModuleClockTests
{
    private const string Url = "http://files.test/plugins";

    private readonly FakeTimeProvider _clock = new(Now);

    private Task<PluginsModuleHost> StartAsync() => PluginsModuleHost.StartAsync(Scenario.Token, clock: _clock);

    private static async Task<FileStorageServer> AddScannedServerAsync(PluginsModuleHost host)
    {
        var server = FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), new UserId(Guid.NewGuid()), "Files", InMemoryFileStorageHandler.TypeName, Url, null);
        server.MarkScanned(Now);
        await host.AddServerAsync(server);
        return server;
    }

    [Fact]
    public async Task ReleasesShowWhenTheyWereUploaded()
    {
        await using var host = await StartAsync();
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());

        _clock.Advance(TimeSpan.FromDays(1));
        await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("1.1.0"));

        Assert.Equal([Now, Now.AddDays(1)], (await Scenario.GetPluginAsync(host, pluginId)).Releases.Select(r => r.UploadedAt));
    }

    [Fact]
    public async Task EveryReleaseShowsItsNewestDocumentation()
    {
        await using var host = await StartAsync();
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin(), new MethodDocumentationInput("Tools.Dim", "Dims", []));

        _clock.Advance(TimeSpan.FromMinutes(1));
        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId, [new MethodDocumentationInput("Tools.Dim", "Dims the light", [])]));
        _clock.Advance(TimeSpan.FromMinutes(1));
        await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("1.1.0"));

        var created = await host.ReadAsync(read => read.Query<PluginDocumentation>().ToDictionaryAsync(d => d.Id.Value, d => d.CreatedAt, Scenario.Token));
        Assert.Equal([Now.AddMinutes(1), Now.AddMinutes(2)], (await Scenario.GetPluginAsync(host, pluginId)).Releases.Select(r => created[r.DocumentationId]));
    }

    [Fact]
    public async Task FileOfAServerIsAsOldAsItsImport()
    {
        await using var host = await StartAsync();
        var server = await AddScannedServerAsync(host);
        host.Files.Put(Url, "lamp.dll", Scenario.Plugin());
        _clock.Advance(TimeSpan.FromMinutes(1));
        await host.ExecuteAsync(new ScanStorageServerCommand(server.Id.Value));

        _clock.Advance(TimeSpan.FromMinutes(5));
        await host.ExecuteAsync(new ImportServerFileCommand(server.Id.Value, "lamp.dll", "hash", null));

        var pluginId = Assert.Single(await Scenario.GetPluginIdsAsync(host, server.Id.Value));
        Assert.Equal(Now.AddMinutes(6), Assert.Single((await Scenario.GetPluginAsync(host, pluginId)).Releases).UploadedAt);
    }

    [Fact]
    public async Task ServerIsScannedAgainExactlyAMinuteLater()
    {
        await using var host = await StartAsync();
        var server = await AddScannedServerAsync(host);

        _clock.Advance(TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1));
        await AssertBrokenAsync<StorageServerMustNotBeScannedRecentlyRule>(() => host.ExecuteAsync(new RequestStorageServerScanCommand(server.Id.Value)));
        await host.ExecuteAsync(new ScanStorageServerCommand(server.Id.Value));
        Assert.DoesNotContain(Url, host.Files.Listed);

        _clock.Advance(TimeSpan.FromTicks(1));
        await host.ExecuteAsync(new RequestStorageServerScanCommand(server.Id.Value));
        await host.ExecuteAsync(new ScanStorageServerCommand(server.Id.Value));
        Assert.Single(host.Files.Listed, Url);
    }
}
