using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetReleaseFile;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeleteUnusedReleaseFile;
using Dara.Modules.Plugins.IntegrationTests.Fakes;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// Dara keeps a file on a server as long as a release needs it, and reads no more of it than it allows
public class PluginFileTests
{
    [Fact]
    public async Task FilesOfARemovedPluginAreDeleted()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var owner = Guid.NewGuid();
        var removed = await Scenario.AddPluginAsync(host, owner, "Tools", Scenario.Plugin());
        await Scenario.UploadReleaseAsync(host, removed, Scenario.Plugin("2.0.0"));
        var other = await Scenario.AddPluginAsync(host, owner, "Other", Scenario.Plugin("3.0.0"));
        Assert.Equal(3, host.Files.Keys.Count);

        await host.ExecuteAsync(new RemovePluginCommand(removed));
        await host.WaitForEmptyQueuesAsync();

        var kept = (await Scenario.GetPluginAsync(host, other)).CurrentReleaseId;
        Assert.Equal([$"users/{owner}/{other}/{kept}.dll"], host.Files.KeysOf(host.DefaultServer.Url));
    }

    [Fact]
    public async Task OwnFileOfTheServerStaysWhenItsPluginIsRemoved()
    {
        const string url = "http://files.example.test/bucket";
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        host.Files.Put(url, "tools.dll", Scenario.Plugin());
        var serverId = await host.ExecuteAsync<RegisterStorageServerCommand, Guid>(
            new RegisterStorageServerCommand(Guid.NewGuid(), "Files", InMemoryFileStorageHandler.TypeName, url, null));
        await host.WaitForEmptyQueuesAsync();
        var pluginId = Assert.Single(await Scenario.GetPluginIdsAsync(host, serverId));
        Assert.Equal(2, host.Files.KeysOf(url).Count);

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal(["tools.dll"], host.Files.KeysOf(url));
    }

    [Fact]
    public async Task FilesAreDeletedOnceTheServerAnswersAgain()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());
        await host.WaitForEmptyQueuesAsync();
        host.Files.IsDown = true;

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));
        await Eventually.WaitUntilAsync(() => host.Files.RefusedCalls >= 2, "two attempts to delete the file");
        Assert.True((await Scenario.GetPluginAsync(host, pluginId)).IsRemoved);
        Assert.Single(host.Files.Keys);

        host.Files.IsDown = false;
        await Eventually.WaitUntilAsync(() => host.Files.Keys.Count == 0, "the file is deleted");
    }

    // the server has the file, Dara does not know it and tells the caller that it failed
    [Fact]
    public async Task FileOfAPluginThatWasNotSavedIsDeleted()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        host.Files.LosesAnswers = true;

        await Assert.ThrowsAsync<FileStorageUnavailableException>(() => Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin()));

        await host.WaitForEmptyQueuesAsync();
        Assert.Empty(host.Files.Keys);
        Assert.Empty(await Scenario.GetPluginIdsAsync(host, host.DefaultServer.Id.Value));
    }

    [Fact]
    public async Task FileOfAReleaseThatWasNotSavedIsDeletedAndTheOlderOneStays()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());
        var file = Assert.Single(host.Files.Keys);
        host.Files.LosesAnswers = true;

        await Assert.ThrowsAsync<FileStorageUnavailableException>(() => Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("2.0.0")));

        await host.WaitForEmptyQueuesAsync();
        Assert.Equal([file], host.Files.Keys);
        Assert.Single((await Scenario.GetPluginAsync(host, pluginId)).Releases);
    }

    // the save worked and only its answer was lost, so the plugin already has the file
    [Fact]
    public async Task FileOfAReleaseIsNotTakenForAnUnusedOne()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());
        var fileKey = Assert.Single(host.Files.KeysOf(host.DefaultServer.Url));

        await host.ExecuteAsync(new DeleteUnusedReleaseFileCommand(host.DefaultServer.Id.Value, fileKey));

        Assert.Equal([fileKey], host.Files.KeysOf(host.DefaultServer.Url));
    }

    [Fact]
    public async Task FileUpToTheLimitIsReadAndALongerOneIsNot()
    {
        var assembly = Scenario.Plugin();

        await using (var host = await PluginsModuleHost.StartAsync(Scenario.Token, MaxFileBytes(assembly.Length)))
        {
            await using var file = await OpenInstalledAsync(host, assembly);
            Assert.Equal(assembly.Length, file!.Length);
        }

        await using (var host = await PluginsModuleHost.StartAsync(Scenario.Token, MaxFileBytes(assembly.Length - 1)))
        {
            var refused = await Assert.ThrowsAsync<ServerFileTooLargeException>(() => OpenInstalledAsync(host, assembly));
            Assert.Equal("The file storage server is unavailable", refused.Message);
        }
    }

    [Fact]
    public async Task ServerThatStopsSendingAFileIsNotWaitedForForever()
    {
        var settings = new Dictionary<string, string?> { ["Modules:Plugins:FileReadTimeout"] = "00:00:00.050" };
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token, settings);
        host.Files.StopsSending = true;

        await Assert.ThrowsAsync<FileStorageUnavailableException>(() => OpenInstalledAsync(host, Scenario.Plugin()).WaitAsync(Eventually.Timeout, Scenario.Token));
    }

    private static Dictionary<string, string?> MaxFileBytes(int bytes)
    {
        return new Dictionary<string, string?> { ["Modules:Plugins:MaxFileBytes"] = bytes.ToString() };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static async Task<Stream?> OpenInstalledAsync(PluginsModuleHost host, byte[] assembly)
    {
        var (_, clientId, _, _) = await Scenario.InstalledPluginAsync(host, assembly);
        return await OpenAsync(host, clientId, Hash(assembly));
    }

    private static Task<Stream?> OpenAsync(PluginsModuleHost host, Guid clientId, string hash)
    {
        return host.QueryAsync<GetReleaseFileQuery, Stream?>(new GetReleaseFileQuery(clientId, hash));
    }
}
