using System.Net;
using Dara.Storage.Api.Tests.Hosting;

namespace Dara.Storage.Api.Tests;

// the plugins the server is built with lie in Plugins/ next to the program; each test adds its own there
public sealed class BuildPluginTests : IDisposable
{
    private readonly StorageServer _server = new();
    private readonly string _name = "Dara.Plugins.Test" + Guid.NewGuid().ToString("N");
    private readonly string _folder;

    public BuildPluginTests()
    {
        _folder = Path.Combine(AppContext.BaseDirectory, "Plugins", _name);
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(Path.Combine(_folder, $"{_name}.dll"), [1]);
        File.WriteAllBytes(Path.Combine(_folder, $"{_name}.documentation.json"), [2]);
        File.WriteAllBytes(Path.Combine(_folder, "Dependency.dll"), [3]);
        File.WriteAllBytes(Path.Combine(_folder, $"{_name}.pdb"), [4]);
    }

    public void Dispose()
    {
        _server.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task PluginsBucketListsTheAssemblyAndTheDocumentationOfABuiltPlugin()
    {
        await _server.SaveAsync($"/{StorageServer.PluginsBucket}/uploaded.dll", 5);

        var files = await _server.ListAsync(StorageServer.PluginsBucket);

        Assert.Equal(StorageServer.Hash(1), files[$"build/{_name}.dll"]);
        Assert.Equal(StorageServer.Hash(2), files[$"build/{_name}.documentation.json"]);
        Assert.Equal(StorageServer.Hash(5), files["uploaded.dll"]);
        Assert.Equal(2, files.Keys.Count(key => key.Contains(_name)));
        Assert.DoesNotContain("build/Dependency.dll", files.Keys);
    }

    [Fact]
    public async Task OtherBucketsDoNotHaveTheBuiltPlugins()
    {
        await _server.SaveAsync("/bucket/a.bin", 5);

        Assert.Equal("a.bin", Assert.Single(await _server.ListAsync("bucket")).Key);
        Assert.Equal(HttpStatusCode.NotFound, (await _server.SendAsync(HttpMethod.Get, "/bucket/build/plugin.dll")).StatusCode);
    }

    [Fact]
    public async Task BuiltPluginIsDownloadedLikeAnyObject()
    {
        var path = $"/{StorageServer.PluginsBucket}/build/{_name}.dll";

        var get = await _server.SendAsync(HttpMethod.Get, path);

        Assert.Equal(StorageServer.ETag(1), get.Headers.ETag?.Tag);
        Assert.Equal([1], await get.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("{0}.pdb")]
    [InlineData("Dependency.dll")]
    [InlineData("{0}%2f{0}.dll")]
    [InlineData("..%2f..%2fDara.Storage.Api.dll")]
    [InlineData("Missing.dll")]
    public async Task OtherFilesOfTheBuildAreNotThere(string file)
    {
        var get = await _server.SendAsync(HttpMethod.Get, $"/{StorageServer.PluginsBucket}/build/{string.Format(file, _name)}");

        await _server.AssertProblemAsync(get, HttpStatusCode.NotFound, "NoSuchKey");
    }

    // the folder of the built plugins lies next to the program
    [Theory]
    [InlineData("../Dara.Storage.Api.dll")]
    [InlineData("../../Dara.Storage.Api.dll")]
    [InlineData("x/../../Dara.Storage.Api.dll")]
    [InlineData("..%5cDara.Storage.Api.dll")]
    public async Task ProgramOfTheServerIsNotReachedThroughTheBuiltPlugins(string path)
    {
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Dara.Storage.Api.dll")));

        Assert.NotEqual(200, await _server.SendRawAsync(HttpMethod.Get, $"/{StorageServer.PluginsBucket}/build/{path}"));
    }

    [Fact]
    public async Task BuiltPluginCannotBeReplacedOrDeleted()
    {
        var path = $"/{StorageServer.PluginsBucket}/build/{_name}.dll";

        await _server.AssertProblemAsync(await _server.PutAsync(path, 9), HttpStatusCode.BadRequest, "InvalidName");
        await _server.AssertProblemAsync(await _server.SendAsync(HttpMethod.Delete, path), HttpStatusCode.BadRequest, "InvalidName");
        Assert.Equal([1], await _server.ReadAsync(path));
    }

    [Fact]
    public async Task NothingIsUploadedNextToTheBuiltPlugins()
    {
        var put = await _server.PutAsync($"/{StorageServer.PluginsBucket}/build/new.dll", 9);

        await _server.AssertProblemAsync(put, HttpStatusCode.BadRequest, "InvalidName");
    }
}
