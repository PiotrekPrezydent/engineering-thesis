using System.Net;
using Dara.Storage.Api.Tests.Hosting;

namespace Dara.Storage.Api.Tests;

public sealed class SizeLimitTests : IDisposable
{
    private readonly StorageServer _server = new(maxBytes: 10);

    public void Dispose() => _server.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObjectOfExactlyTheLimitIsSaved(bool chunked)
    {
        var content = new byte[10];

        var put = await PutAsync(chunked, content);

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(content, await _server.ReadAsync("/bucket/a.bin"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObjectOverTheLimitIsRefusedAndLeavesNothing(bool chunked)
    {
        var put = await PutAsync(chunked, new byte[11]);

        await _server.AssertProblemAsync(put, HttpStatusCode.RequestEntityTooLarge, "EntityTooLarge");
        Assert.Equal(HttpStatusCode.NotFound, (await _server.SendAsync(HttpMethod.Get, "/bucket/a.bin")).StatusCode);
        Assert.Empty(_server.FilesOnTheDisk());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefusedUploadKeepsTheEarlierObject(bool chunked)
    {
        await _server.SaveAsync("/bucket/a.bin", 1, 2, 3);

        await PutAsync(chunked, new byte[11]);

        Assert.Equal([1, 2, 3], await _server.ReadAsync("/bucket/a.bin"));
        Assert.Single(_server.FilesOnTheDisk());
    }

    // the largest file Dara.Api takes from an account, Plugins:MaxUploadBytes
    [Fact]
    public async Task LargestUploadOfDaraFitsWithTheDefaultLimit()
    {
        using var server = new StorageServer();

        using var put = await server.PutAsync("/bucket/a.bin", new byte[20 * 1024 * 1024]);

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
    }

    // kestrel alone would end every upload over 30 MB
    [Fact]
    public async Task LimitOverTheOneOfTheWebServerCounts()
    {
        using var server = new StorageServer(maxBytes: 32 * 1024 * 1024, onNetwork: true);

        using var put = await server.PutAsync("/bucket/a.bin", new byte[31 * 1024 * 1024]);

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
    }

    private Task<HttpResponseMessage> PutAsync(bool chunked, byte[] content)
    {
        return chunked ? _server.PutChunkedAsync("/bucket/a.bin", content) : _server.PutAsync("/bucket/a.bin", content);
    }
}
