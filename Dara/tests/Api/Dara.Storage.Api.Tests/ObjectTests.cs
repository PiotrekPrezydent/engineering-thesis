using System.Net;
using Dara.Storage.Api.Tests.Hosting;

namespace Dara.Storage.Api.Tests;

public sealed class ObjectTests : IDisposable
{
    private readonly StorageServer _server = new();

    public void Dispose() => _server.Dispose();

    [Fact]
    public async Task SavedObjectIsReadBackWithItsHashAsTheETag()
    {
        byte[] content = [.. "hello storage"u8];

        var put = await _server.PutAsync("/bucket/dir/file.bin", content);
        var get = await _server.SendAsync(HttpMethod.Get, "/bucket/dir/file.bin");

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(StorageServer.ETag(content), put.Headers.ETag?.Tag);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(StorageServer.ETag(content), get.Headers.ETag?.Tag);
        Assert.Equal("application/octet-stream", get.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content, await get.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HeadTellsTheSizeAndTheETagWithoutTheContent()
    {
        var content = new byte[1234];
        await _server.SaveAsync("/bucket/a.bin", content);

        var head = await _server.SendAsync(HttpMethod.Head, "/bucket/a.bin");

        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.Equal(content.Length, head.Content.Headers.ContentLength);
        Assert.Equal(StorageServer.ETag(content), head.Headers.ETag?.Tag);
        Assert.Empty(await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SecondUploadReplacesTheObject()
    {
        await _server.SaveAsync("/bucket/a.bin", 1, 2, 3);

        await _server.SaveAsync("/bucket/a.bin", 9, 8);

        Assert.Equal([9, 8], await _server.ReadAsync("/bucket/a.bin"));
        Assert.Equal(StorageServer.Hash(9, 8), Assert.Single(await _server.ListAsync("bucket")).Value);
    }

    [Fact]
    public async Task DeletedObjectIsGone()
    {
        await _server.SaveAsync("/bucket/a.bin", 1, 2, 3);

        var delete = await _server.SendAsync(HttpMethod.Delete, "/bucket/a.bin");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _server.SendAsync(HttpMethod.Head, "/bucket/a.bin")).StatusCode);
        await _server.AssertProblemAsync(await _server.SendAsync(HttpMethod.Get, "/bucket/a.bin"), HttpStatusCode.NotFound, "NoSuchKey");
        Assert.Empty(await _server.ListAsync("bucket"));
    }

    [Theory]
    [InlineData("/bucket/never.bin")]
    [InlineData("/never/dir/never.bin")]
    public async Task DeleteOfAMissingObjectSucceeds(string path)
    {
        await _server.SaveAsync("/bucket/a.bin", 1);

        var delete = await _server.SendAsync(HttpMethod.Delete, path);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal([1], await _server.ReadAsync("/bucket/a.bin"));
    }

    [Fact]
    public async Task ObjectsOutliveTheServerProcess()
    {
        var folder = StorageServer.NewFolder();
        var earlier = new StorageServer(folder: folder);
        await earlier.SaveAsync("/bucket/a.bin", 1, 2, 3);
        earlier.Stop();

        using var later = new StorageServer(folder: folder);

        Assert.Equal([1, 2, 3], await later.ReadAsync("/bucket/a.bin"));
    }

    [Theory]
    [InlineData("/bucket/a", "/bucket/a/b.bin")]
    [InlineData("/bucket/a/b.bin", "/bucket/a")]
    [InlineData("/bucket/a", "/bucket/a/b/c.bin")]
    public async Task ObjectCannotBeAFolderOfAnother(string saved, string refused)
    {
        await _server.SaveAsync(saved, 1);

        var put = await _server.PutAsync(refused, 2);

        await _server.AssertProblemAsync(put, HttpStatusCode.Conflict, "KeyConflict");
        Assert.Equal([1], await _server.ReadAsync(saved));
    }

    [Fact]
    public async Task KeyOfAnEmptiedFolderIsFreeAgain()
    {
        await _server.SaveAsync("/bucket/a/b.bin", 1);
        await _server.SendAsync(HttpMethod.Delete, "/bucket/a/b.bin");

        await _server.SaveAsync("/bucket/a", 2);

        Assert.Equal([2], await _server.ReadAsync("/bucket/a"));
    }
}
