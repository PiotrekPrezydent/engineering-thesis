using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Dara.Api.SystemTests.Hosting;
using Dara.Contracts.Notifications;
using Dara.Contracts.Plugins;

namespace Dara.Api.SystemTests.ClientServer;

// the panel manages collections, plugins and installations over http, the client device gets only a signal over the
// hub, reads its plugins, downloads the file by hash and confirms it; the model of the client sees what is switched on
public class PluginsHttpTests
{
    private const string Switch = "Lights.Switch";

    [Fact]
    public async Task PluginGoesFromThePanelToTheClientAndItsFunctionToTheParticipant()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var client = await host.ConnectAsync("plugins-user", cancellationToken);
        var panel = await host.PanelOfAsync(client);
        var file = ModulesHost.SampleFile("Lights");

        var collectionId = await panel.CreateCollectionAsync("Home");
        var pluginId = await panel.AddPluginAsync(collectionId, "Lights", file);
        var available = Assert.Single(await ReadAsync<List<AvailablePluginResponse>>(await panel.GetAvailablePluginsAsync(client.ClientId)));
        Assert.Equal((pluginId, false), (available.PluginId, available.IsInstalled));

        var installationId = await InstallAsync(panel, client, pluginId);

        // the client gets only a signal and reads its state over http
        await client.Events.WaitForAsync<ClientPluginsChangedNotification>(n => n.ClientId == client.ClientId, "signal after the install");
        var wanted = Assert.Single(await client.Api.GetCurrentClientPluginsAsync(cancellationToken));
        Assert.Equal((installationId, "Lights", false), (wanted.PluginInstallationId, wanted.PluginName, wanted.IsEnabled));
        Assert.Equal((null, null), (wanted.InstalledReleaseId, wanted.InstalledReleaseHash));
        Assert.Empty(wanted.Functions);

        var download = await client.DownloadPluginFileAsync(wanted.ReleaseHash);
        await AppHubTestHost.EnsureAsync(download, "download of the file");
        var downloaded = await download.Content.ReadAsByteArrayAsync(cancellationToken);
        Assert.Equal(file, downloaded);
        Assert.Equal(wanted.ReleaseHash, Convert.ToHexStringLower(SHA256.HashData(downloaded)));

        await AppHubTestHost.EnsureAsync(await client.ConfirmPluginAsync(installationId, wanted.ReleaseId, wanted.ReleaseHash), "confirmation");
        var confirmed = Assert.Single(await client.Api.GetCurrentClientPluginsAsync(cancellationToken));
        Assert.Equal((wanted.ReleaseId, wanted.ReleaseHash), (confirmed.InstalledReleaseId, confirmed.InstalledReleaseHash));
        var installed = Assert.Single(await panel.ReadInstallationsAsync(client.ClientId));
        Assert.Equal(("Installed", false), (installed.Status, installed.IsEnabled));
        Assert.Equal(["Lights.SetBrightness", "Lights.SetColor", "Lights.Switch"], installed.Functions.Select(f => f.Name));

        await AppHubTestHost.EnsureAsync(await panel.EnableInstallationAsync(client.ClientId, installationId), "plugin enabled");
        await AppHubTestHost.EnsureAsync(await panel.EnableFunctionAsync(client.ClientId, installationId, Switch), "function enabled");

        await ModulesHost.WaitUntilAsync(async () => (await host.GetParticipantFunctionNamesAsync(client.ClientId)).SequenceEqual([Switch]),
            "the enabled function in orchestration");
        var running = Assert.Single(await client.Api.GetCurrentClientPluginsAsync(cancellationToken));
        Assert.True(running.IsEnabled);
        var function = Assert.Single(running.Functions);
        Assert.True(function.MethodName == "Switch" && function.TypeName.EndsWith(".Lights"), $"{function.TypeName}.{function.MethodName}");
        await ModulesHost.WaitUntilAsync(() => Task.FromResult(client.Events.Received<ClientPluginsChangedNotification>().Count >= 2), "signals after the changes");
    }

    [Fact]
    public async Task FileThatIsNotAnAssemblyIsRefusedWithItsProblems()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var client = await host.ConnectAsync("bad-file-user", cancellationToken);
        var panel = await host.PanelOfAsync(client);
        var collectionId = await panel.CreateCollectionAsync("Broken");

        var response = await panel.UploadPluginAsync(collectionId, "Broken", "this is not a dll"u8.ToArray());

        var problem = await PanelTestClient.ProblemAsync(response);
        Assert.Equal((400, "plugin_rejected"), (problem.Status, problem.Code));
        Assert.False(string.IsNullOrWhiteSpace(problem.Detail));
        Assert.NotEmpty(await PanelTestClient.ProblemListAsync(response));
        var plugins = await ReadAsync<List<PluginSummaryResponse>>(await panel.SendAsync(HttpMethod.Get, PluginRoutes.CollectionPlugins(collectionId)));
        Assert.Empty(plugins);

        // a good plugin with a bad new release keeps its current release
        var pluginId = await panel.AddPluginAsync(collectionId, "Lights", ModulesHost.SampleFile("Lights"));
        var badRelease = await panel.UploadReleaseAsync(pluginId, [1, 2, 3]);
        Assert.Equal(HttpStatusCode.BadRequest, badRelease.StatusCode);
        Assert.NotEmpty(await PanelTestClient.ProblemListAsync(badRelease));
        var details = await ReadAsync<PluginDetailsResponse>(await panel.GetPluginAsync(pluginId));
        Assert.Single(details.Releases);
    }

    [Theory]
    [InlineData(2049)]
    [InlineData(1024 * 1024)]
    public async Task FileAboveTheLimitIsRefusedWith413AndAForeignPluginWith403(int size)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, pluginMaxUploadBytes: 2048);
        var client = await host.ConnectAsync("big-file-user", cancellationToken);
        var panel = await host.PanelOfAsync(client);
        var collectionId = await panel.CreateCollectionAsync("Big");
        var file = new byte[size];

        // the permission on the collection or the plugin comes before the size check of the endpoint (ADR-0035), so a
        // release of a plugin nobody gave the caller is refused with 403; a body above the request limit of the host
        // is refused with 413 before any filter runs
        var plugin = await PanelTestClient.ProblemAsync(await panel.UploadPluginAsync(collectionId, "Huge", file));
        var release = await PanelTestClient.ProblemAsync(await panel.UploadReleaseAsync(Guid.NewGuid(), file));

        Assert.Equal((413, "file_too_large"), (plugin.Status, plugin.Code));
        Assert.Contains("2048", plugin.Detail);
        Assert.Contains((release.Status, release.Code), new[] { (403, "forbidden"), (413, "file_too_large") });
        Assert.Empty(await ReadAsync<List<PluginSummaryResponse>>(await panel.SendAsync(HttpMethod.Get, PluginRoutes.CollectionPlugins(collectionId))));
    }

    [Fact]
    public async Task UninstallLeavesTheParticipantWithoutTools()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var client = await host.ConnectAsync("uninstalling-user", cancellationToken);
        var panel = await host.PanelOfAsync(client);
        var (pluginId, _) = await SwitchOnLightsAsync(host, client, panel, cancellationToken);

        await AppHubTestHost.EnsureAsync(await panel.UninstallAsync(client.ClientId, pluginId), "uninstall");

        await ModulesHost.WaitUntilAsync(async () => (await host.GetParticipantFunctionNamesAsync(client.ClientId)).Count == 0, "no tools in orchestration");
        Assert.Empty(await client.Api.GetCurrentClientPluginsAsync(cancellationToken));
        Assert.Empty(await panel.ReadInstallationsAsync(client.ClientId));
    }

    [Fact]
    public async Task ForeignClientsInstallationsAndFilesAreNotFoundAndARepeatedInstallConflicts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var mine = await host.ConnectAsync("owning-user", cancellationToken);
        var spare = await host.ConnectAnotherClientAsync(mine, cancellationToken);
        var stranger = await host.ConnectAsync("stranger-user", cancellationToken);
        var panel = await host.PanelOfAsync(mine);
        var strangerPanel = await host.PanelOfAsync(stranger);
        var (pluginId, installationId) = await SwitchOnLightsAsync(host, mine, panel, cancellationToken);
        var wanted = Assert.Single(await mine.Api.GetCurrentClientPluginsAsync(cancellationToken));

        var twice = await PanelTestClient.ProblemAsync(await panel.InstallAsync(mine.ClientId, pluginId));
        Assert.Equal((409, "conflict", "PluginCannotBeAddedTwiceRule"), (twice.Status, twice.Code, twice.Rule));

        // the installation is on another client of the account, so the panel does not find it there
        var otherClient = await PanelTestClient.ProblemAsync(await panel.DisableInstallationAsync(spare.ClientId, installationId));
        Assert.Equal((404, "not_found"), (otherClient.Status, otherClient.Code));
        var foreignPanel = await PanelTestClient.ProblemAsync(await strangerPanel.DisableInstallationAsync(mine.ClientId, installationId));
        Assert.Equal(404, foreignPanel.Status);
        var foreignInstall = await PanelTestClient.ProblemAsync(await strangerPanel.InstallAsync(mine.ClientId, pluginId));
        Assert.Equal(404, foreignInstall.Status);

        // only the target release of an own installation can be downloaded or confirmed
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DownloadPluginFileAsync(wanted.ReleaseHash)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mine.DownloadPluginFileAsync(new string('a', 64))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mine.DownloadPluginFileAsync("not-a-hash")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.ConfirmPluginAsync(installationId, wanted.ReleaseId, wanted.ReleaseHash)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mine.DownloadPluginFileAsync(wanted.ReleaseHash)).StatusCode);

        // a hash that is not the one of the release is refused
        var wrongHash = await mine.ConfirmPluginAsync(installationId, wanted.ReleaseId, new string('0', 64));
        Assert.Equal(HttpStatusCode.BadRequest, wrongHash.StatusCode);
    }

    private static async Task<Guid> InstallAsync(PanelTestClient panel, HubTestClient client, Guid pluginId)
    {
        var response = await panel.InstallAsync(client.ClientId, pluginId);
        await AppHubTestHost.EnsureAsync(response, "install");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedResponse>())!.Id;
    }

    // the lights of the sample plugins in a collection of the account, installed, confirmed by the client and switched on
    // with Lights.Switch, which orchestration has by the time this returns
    private static async Task<(Guid PluginId, Guid InstallationId)> SwitchOnLightsAsync(AppHubTestHost host, HubTestClient client, PanelTestClient panel,
        CancellationToken cancellationToken)
    {
        var collectionId = await panel.CreateCollectionAsync("Home");
        var pluginId = await panel.AddPluginAsync(collectionId, "Lights", ModulesHost.SampleFile("Lights"));
        var installationId = await InstallAsync(panel, client, pluginId);

        var wanted = Assert.Single(await client.Api.GetCurrentClientPluginsAsync(cancellationToken));
        await AppHubTestHost.EnsureAsync(await client.ConfirmPluginAsync(installationId, wanted.ReleaseId, wanted.ReleaseHash), "confirmation");
        await AppHubTestHost.EnsureAsync(await panel.EnableInstallationAsync(client.ClientId, installationId), "plugin enabled");
        await AppHubTestHost.EnsureAsync(await panel.EnableFunctionAsync(client.ClientId, installationId, Switch), "function enabled");
        await ModulesHost.WaitUntilAsync(async () => (await host.GetParticipantFunctionNamesAsync(client.ClientId)).SequenceEqual([Switch]),
            "the enabled function in orchestration");

        return (pluginId, installationId);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        await AppHubTestHost.EnsureAsync(response, typeof(T).Name);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
