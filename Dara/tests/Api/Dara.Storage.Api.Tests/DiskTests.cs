using System.Net;
using Dara.Storage.Api.Tests.Hosting;

namespace Dara.Storage.Api.Tests;

// several requests for one object at once and a disk that refuses
public sealed class DiskTests : IDisposable
{
    // more than the server and the client keep in memory, so a started download still reads the file
    private const int BigObjectBytes = 8 * 1024 * 1024;

    private readonly StorageServer _server = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _server.Dispose();

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task StartedDownloadEndsWithTheOldContent(string change)
    {
        var content = new byte[BigObjectBytes];
        Array.Fill(content, (byte)1);
        await _server.SaveAsync("/bucket/a.bin", content);
        using var download = await _server.Client.GetAsync("/bucket/a.bin", HttpCompletionOption.ResponseHeadersRead, Cancellation);

        var changed = change == "PUT" ? await _server.PutAsync("/bucket/a.bin", 2) : await _server.SendAsync(HttpMethod.Delete, "/bucket/a.bin");
        var downloaded = await download.Content.ReadAsByteArrayAsync(Cancellation);

        Assert.True(changed.IsSuccessStatusCode, $"{change} gave {changed.StatusCode}");
        Assert.Equal(StorageServer.ETag(content), download.Headers.ETag?.Tag);
        Assert.Equal(StorageServer.Hash(content), StorageServer.Hash(downloaded));
    }

    [Fact]
    public async Task ParallelUploadsAndDownloadsOfOneObjectAllSucceedWithAMatchingETag()
    {
        const int Rounds = 40;
        await _server.SaveAsync("/bucket/a.bin", NewContent(0));

        var writers = Enumerable.Range(1, 4).Select(writer => Task.Run(async () =>
        {
            for (var round = 0; round < Rounds; round++)
            {
                var content = NewContent((byte)(writer * Rounds + round));
                using var put = await _server.PutAsync("/bucket/a.bin", content);
                Assert.Equal(HttpStatusCode.OK, put.StatusCode);
                Assert.Equal(StorageServer.ETag(content), put.Headers.ETag?.Tag);
            }
        }, Cancellation));
        var readers = Enumerable.Range(1, 4).Select(_ => Task.Run(async () =>
        {
            for (var round = 0; round < Rounds; round++)
            {
                using var get = await _server.SendAsync(HttpMethod.Get, "/bucket/a.bin");
                Assert.Equal(HttpStatusCode.OK, get.StatusCode);
                Assert.Equal(StorageServer.ETag(await get.Content.ReadAsByteArrayAsync(Cancellation)), get.Headers.ETag?.Tag);
            }
        }, Cancellation));

        await Task.WhenAll([.. writers, .. readers]);
        Assert.Single(_server.FilesOnTheDisk());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task ObjectHeldByAnotherProgramIsAConflict(string method)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "only windows refuses a file that another program holds");
        await _server.SaveAsync("/bucket/a.bin", 1);

        using (File.Open(Path.Combine(_server.Root, "bucket", "a.bin"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var response = method == "PUT" ? await _server.PutAsync("/bucket/a.bin", 2) : await _server.SendAsync(new HttpMethod(method), "/bucket/a.bin");
            await _server.AssertProblemAsync(response, HttpStatusCode.Conflict, "ObjectInUse");
        }

        Assert.Equal([1], await _server.ReadAsync("/bucket/a.bin"));
        Assert.Single(_server.FilesOnTheDisk());
    }

    [Fact]
    public async Task UploadToADiskThatRefusesTellsTheStorageIsUnavailable()
    {
        // a file where the folder of the objects should be
        await File.WriteAllBytesAsync(_server.Root, [], Cancellation);

        var put = await _server.PutAsync("/bucket/a.bin", 1);

        await _server.AssertProblemAsync(put, HttpStatusCode.ServiceUnavailable, "StorageUnavailable");
    }

    private static byte[] NewContent(byte value)
    {
        var content = new byte[2000 + value];
        Array.Fill(content, value);
        return content;
    }
}
