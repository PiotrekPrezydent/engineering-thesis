using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Dara.Api.SystemTests.Hosting;
using Dara.Contracts.Errors;
using Dara.Contracts.Plugins;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.Collections.CreateCollection;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Modules.Plugins.Infrastructure.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Api.SystemTests.ClientServer;

// plugin files lie on Dara.Storage.Api (TASK-ENG-064): the panel uploads through the api of Dara, which sends the file to
// <container path>/<remote file name> of the default file storage server; the client downloads through the api of Dara,
// which checks the bytes against the hash of the release and keeps the time of the last good check
public class PluginFilesStorageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UploadedReleasesLieInTheFolderOfTheCollectionAndADownloadValidatesThem(bool isDefault)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var client = await host.ConnectAsync("storage-user", cancellationToken);
        var panel = await host.PanelOfAsync(client);
        var first = ModulesHost.SampleFile("Lights");
        var second = ModulesHost.SampleFile("Music");

        var collectionId = isDefault ? await CreateDefaultCollectionAsync(host, client.UserId) : await panel.CreateCollectionAsync("Home");
        var pluginId = await panel.AddPluginAsync(collectionId, "Lights", first);
        await AppHubTestHost.EnsureAsync(await panel.UploadReleaseAsync(pluginId, second), "second release");

        var folder = isDefault ? $"server/{collectionId}" : $"users/{client.UserId}/{collectionId}";
        string[] expected = [$"{folder}/{pluginId}/{Hash(first)}.dll", $"{folder}/{pluginId}/{Hash(second)}.dll"];
        Assert.Equal(expected.Order(), host.Storage.Keys().Order());
        Assert.Equal(second, await File.ReadAllBytesAsync(host.Storage.PathOf($"{folder}/{pluginId}/{Hash(second)}.dll"), cancellationToken));

        await AppHubTestHost.EnsureAsync(await panel.InstallAsync(client.ClientId, pluginId), "install");
        var wanted = Assert.Single(await client.Api.GetCurrentClientPluginsAsync(cancellationToken));
        Assert.Equal(Hash(second), wanted.ReleaseHash);
        Assert.Null(await LastValidatedAtAsync(host, wanted.ReleaseHash));
        var before = DateTime.UtcNow;

        var download = await client.DownloadPluginFileAsync(wanted.ReleaseHash);

        await AppHubTestHost.EnsureAsync(download, "download");
        Assert.Equal(second, await download.Content.ReadAsByteArrayAsync(cancellationToken));
        var validated = await LastValidatedAtAsync(host, wanted.ReleaseHash);
        Assert.NotNull(validated);
        Assert.InRange(validated.Value, before, DateTime.UtcNow);
    }

    [Fact]
    public async Task FileChangedOnTheStorageServerIsRefusedWith502AndKeepsTheDate()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var client = await host.ConnectAsync("storage-user", cancellationToken);
        var panel = await host.PanelOfAsync(client);
        var file = ModulesHost.SampleFile("Lights");
        var collectionId = await panel.CreateCollectionAsync("Home");
        var pluginId = await panel.AddPluginAsync(collectionId, "Lights", file);
        await AppHubTestHost.EnsureAsync(await panel.InstallAsync(client.ClientId, pluginId), "install");
        await AppHubTestHost.EnsureAsync(await client.DownloadPluginFileAsync(Hash(file)), "first download");
        var validated = await LastValidatedAtAsync(host, Hash(file));

        var key = Assert.Single(host.Storage.Keys());
        await File.WriteAllBytesAsync(host.Storage.PathOf(key), [1, 2, 3], cancellationToken);
        var download = await client.DownloadPluginFileAsync(Hash(file));

        var problem = await PanelTestClient.ProblemAsync(download);
        Assert.Equal((502, ApiErrorCodes.PluginFileMismatch), (problem.Status, problem.Code));
        Assert.Equal(validated, await LastValidatedAtAsync(host, Hash(file)));

        File.Delete(host.Storage.PathOf(key));
        Assert.Equal(HttpStatusCode.NotFound, (await client.DownloadPluginFileAsync(Hash(file))).StatusCode);
    }

    [Fact]
    public async Task StorageServerThatRefusesTheKeyGives503AndNoPlugin()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var client = await host.ConnectAsync("storage-user", cancellationToken);
        var panel = await host.PanelOfAsync(client);
        var collectionId = await panel.CreateCollectionAsync("Home");
        await ChangeDefaultServerKeyAsync(host.PluginsRoot, "not-the-key");

        var response = await panel.UploadPluginAsync(collectionId, "Lights", ModulesHost.SampleFile("Lights"));

        var problem = await PanelTestClient.ProblemAsync(response);
        Assert.Equal((503, ApiErrorCodes.FileStorageUnavailable), (problem.Status, problem.Code));
        Assert.DoesNotContain("not-the-key", problem.Detail);
        Assert.Empty(host.Storage.Keys());
        Assert.Empty(await ReadAsync<List<PluginSummaryResponse>>(await panel.SendAsync(HttpMethod.Get, PluginRoutes.CollectionPlugins(collectionId))));
    }

    [Fact]
    public async Task HandlerOfDaraStorageAnswersNullForAMissingFileAndUnavailableForADeadServer()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var storage = new StorageApiTestServer();
        var server = new FileStorageServerInfo(storage.DefaultServer.Id.Value, "Dara storage", DaraStorageFileStorageHandler.Type,
            storage.DefaultServer.Url, storage.DefaultServer.AuthConfig);
        var location = new StoredFileLocation("server/collection", "plugin/file.dll");

        Assert.Null(await storage.Handler.OpenAsync(server, location, cancellationToken));
        await storage.Handler.UploadAsync(server, location, new MemoryStream([1, 2]), cancellationToken);
        await using (var stream = await storage.Handler.OpenAsync(server, location, cancellationToken))
            Assert.Equal(2, stream!.Length);
        await storage.Handler.DeleteAsync(server, location, cancellationToken);
        Assert.Null(await storage.Handler.OpenAsync(server, location, cancellationToken));

        // nothing listens on the discard port of the loopback
        var dead = new DaraStorageFileStorageHandler(new HttpClient { Timeout = TimeSpan.FromSeconds(5) });
        var exception = await Assert.ThrowsAsync<FileStorageUnavailableException>(
            () => dead.OpenAsync(server with { Url = "http://127.0.0.1:9/dara-plugins" }, location, cancellationToken));
        Assert.Equal("Dara storage", exception.ServerName);
    }

    private static string Hash(byte[] file) => Convert.ToHexStringLower(SHA256.HashData(file));

    // the api has no route for a collection of the server, an administrator creates it by the command
    private static async Task<Guid> CreateDefaultCollectionAsync(AppHubTestHost host, Guid creatorId)
    {
        await using var scope = host.PluginsRoot.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPluginsModule>()
            .ExecuteCommandAsync<CreateCollectionCommand, Guid>(new CreateCollectionCommand(creatorId, "Server", null, IsDefault: true));
    }

    private static Task<DateTime?> LastValidatedAtAsync(AppHubTestHost host, string hash)
    {
        return ModulesHost.ReadAsync(host.PluginsRoot, model => model.Query<PluginRelease>().Where(r => r.Hash == hash).Select(r => r.LastValidatedAt).SingleAsync());
    }

    private static async Task ChangeDefaultServerKeyAsync(PluginsCompositionRoot root, string apiKey)
    {
        await using var scope = root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsContext>();
        var server = await context.FileStorageServers.SingleAsync(s => s.IsDefault);
        server.ChangeConnection(server.Url, $$"""{"apiKey":"{{apiKey}}"}""");
        await context.SaveChangesAsync();
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        await AppHubTestHost.EnsureAsync(response, typeof(T).Name);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
