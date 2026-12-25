using Dara.Storage.Api.Tests.Hosting;

namespace Dara.Storage.Api.Tests;

public sealed class FileListTests : IDisposable
{
    private readonly StorageServer _server = new();

    public void Dispose() => _server.Dispose();

    [Fact]
    public async Task ListTellsEveryKeyOfTheBucketWithItsHash()
    {
        await _server.SaveAsync("/bucket/a.bin", 1);
        await _server.SaveAsync("/bucket/deep/er/b.bin", 2);
        await _server.SaveAsync("/other/c.bin", 3);

        var files = await _server.ListAsync("bucket");

        Assert.Equal(
            new Dictionary<string, string> { ["a.bin"] = StorageServer.Hash(1), ["deep/er/b.bin"] = StorageServer.Hash(2) },
            files);
    }

    [Fact]
    public async Task BucketNobodyWroteToIsEmpty()
    {
        await _server.SaveAsync("/other/c.bin", 3);

        Assert.Empty(await _server.ListAsync("bucket"));
    }

    [Fact]
    public async Task FileOfAnUploadThatStillRunsIsNotListed()
    {
        await _server.SaveAsync("/bucket/a.bin", 1);
        await File.WriteAllBytesAsync(
            Path.Combine(_server.Root, "bucket", "b.bin.0123456789abcdef0123456789abcdef.tmp"), [2], TestContext.Current.CancellationToken);

        Assert.Equal("a.bin", Assert.Single(await _server.ListAsync("bucket")).Key);
    }
}
