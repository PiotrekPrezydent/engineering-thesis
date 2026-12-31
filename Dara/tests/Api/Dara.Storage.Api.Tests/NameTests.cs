using System.Net;
using Dara.Storage.Api.Tests.Hosting;

namespace Dara.Storage.Api.Tests;

public sealed class NameTests : IDisposable
{
    private const string TemporaryName = "a.bin.0123456789abcdef0123456789abcdef.tmp";

    private readonly StorageServer _server = new();

    public void Dispose() => _server.Dispose();

    public static TheoryData<string> BadPaths =>
    [
        "/bucket/%2e%2e%2fb.bin",
        "/bucket/a//b.bin",
        "/bucket/a/",
        "/Bucket/b.bin",
        "/bucket/B.bin",
        "/bucket/a%20b.bin",
        "/bucket/a%5cb.bin",
        "/bucket/c:b.bin",
        "/bucket/b.bin%0a",
        $"/bucket/{TemporaryName}",
        $"/bucket/dir/{TemporaryName}",
        // windows drops a dot at the end, so this is the name above
        $"/bucket/{TemporaryName}.",
        $"/bucket/{new string('a', 219)}"
    ];

    [Theory]
    [MemberData(nameof(BadPaths))]
    public async Task UnsafeNameIsRefusedForEveryOperation(string path)
    {
        await _server.AssertProblemAsync(await _server.PutAsync(path, 1), HttpStatusCode.BadRequest, "InvalidName");
        await _server.AssertProblemAsync(await _server.SendAsync(HttpMethod.Get, path), HttpStatusCode.BadRequest, "InvalidName");
        await _server.AssertProblemAsync(await _server.SendAsync(HttpMethod.Delete, path), HttpStatusCode.BadRequest, "InvalidName");
        Assert.Equal(HttpStatusCode.BadRequest, (await _server.SendAsync(HttpMethod.Head, path)).StatusCode);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(_server.Root)!, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("/bucket/../b.bin")]
    [InlineData("/bucket/../../b.bin")]
    [InlineData("/bucket/a/../b.bin")]
    [InlineData("/bucket/./b.bin")]
    [InlineData("/../b.bin")]
    [InlineData("/./b.bin")]
    public async Task PathThatClimbsOutOfItsFolderIsRefused(string path)
    {
        var folder = Path.GetDirectoryName(_server.Root)!;
        Directory.CreateDirectory(Path.Combine(_server.Root, "bucket"));
        string[] targets = [Path.Combine(folder, "b.bin"), Path.Combine(_server.Root, "b.bin"), Path.Combine(_server.Root, "bucket", "b.bin")];
        foreach (var target in targets)
            await File.WriteAllBytesAsync(target, [1], TestContext.Current.CancellationToken);

        Assert.Equal(400, await _server.SendRawAsync(HttpMethod.Get, path));
        Assert.Equal(400, await _server.SendRawAsync(HttpMethod.Put, path));
        Assert.Equal(400, await _server.SendRawAsync(HttpMethod.Delete, path));
        Assert.All(targets, target => Assert.Equal([1], File.ReadAllBytes(target)));
    }

    public static TheoryData<string> GoodPaths =>
    [
        "/bucket/a-b_c.1.bin",
        "/bucket/deep/er/file",
        "/bucket/x.tmp",
        "/bucket/..a",
        $"/bucket/{new string('a', 218)}"
    ];

    [Theory]
    [MemberData(nameof(GoodPaths))]
    public async Task SafeNameIsSavedAndListedAsGiven(string path)
    {
        await _server.SaveAsync(path, 1);

        Assert.Equal([1], await _server.ReadAsync(path));
        Assert.Equal(path["/bucket/".Length..], Assert.Single(await _server.ListAsync("bucket")).Key);
    }

    [Theory]
    [InlineData("Bucket")]
    [InlineData("a%20b")]
    [InlineData("%2e%2e%2ffiles")]
    public async Task ListOfABucketWithAnUnsafeNameIsRefused(string bucket)
    {
        var response = await _server.SendAsync(HttpMethod.Get, $"/{bucket}");

        await _server.AssertProblemAsync(response, HttpStatusCode.BadRequest, "InvalidName");
    }
}
