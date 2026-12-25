using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;
using Dara.Modules.Plugins.Application.Installations.Queries.GetReleaseFile;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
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
        await host.WaitForCascadesAsync();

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
        await host.WaitForCascadesAsync();
        var pluginId = Assert.Single(await Scenario.GetPluginIdsAsync(host, serverId));
        Assert.Equal(2, host.Files.KeysOf(url).Count);

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));
        await host.WaitForCascadesAsync();

        Assert.Equal(["tools.dll"], host.Files.KeysOf(url));
    }

    [Fact]
    public async Task FilesAreDeletedOnceTheServerAnswersAgain()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());
        await host.WaitForCascadesAsync();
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

        await host.WaitForCascadesAsync();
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

        await host.WaitForCascadesAsync();
        Assert.Equal([file], host.Files.Keys);
        Assert.Single((await Scenario.GetPluginAsync(host, pluginId)).Releases);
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
            var refused = await Assert.ThrowsAsync<FileStorageUnavailableException>(() => OpenInstalledAsync(host, assembly));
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

    // the copy lives on the disk only while somebody reads it
    [Fact]
    public async Task DownloadLeavesNoTemporaryFile()
    {
        var assembly = Scenario.Plugin();
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, _) = await Scenario.InstalledPluginAsync(host, assembly);
        var before = TemporaryFiles();

        var file = (FileStream)(await OpenAsync(host, clientId, Hash(assembly)))!;
        Assert.Contains(file.Name, TemporaryFiles());
        await file.DisposeAsync();
        Assert.False(File.Exists(file.Name));

        // the same after a failure in the middle of the copy; files of tests that run now go away too
        host.Files.Replace(Hash(assembly), [1, 2, 3]);
        await Assert.ThrowsAsync<ReleaseFileMismatchException>(() => OpenAsync(host, clientId, Hash(assembly)));
        var left = TemporaryFiles().Except(before).ToList();
        await Eventually.WaitUntilAsync(() => left.All(f => !File.Exists(f)), "no temporary file is left");
    }

    private static Dictionary<string, string?> MaxFileBytes(int bytes)
    {
        return new Dictionary<string, string?> { ["Modules:Plugins:MaxFileBytes"] = bytes.ToString() };
    }

    private static List<string> TemporaryFiles() => Directory.GetFiles(Path.GetTempPath(), "dara-release-*.tmp").ToList();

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
