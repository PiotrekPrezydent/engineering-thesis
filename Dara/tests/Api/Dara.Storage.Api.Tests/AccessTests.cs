using System.Net;
using Dara.Storage.Api.Tests.Hosting;

namespace Dara.Storage.Api.Tests;

public sealed class AccessTests
{
    [Theory]
    [InlineData("GET", "/bucket")]
    [InlineData("GET", "/bucket/a.bin")]
    [InlineData("HEAD", "/bucket/a.bin")]
    [InlineData("PUT", "/bucket/a.bin")]
    [InlineData("DELETE", "/bucket/a.bin")]
    public async Task RequestWithoutAKeyIsRefusedAndChangesNothing(string method, string path)
    {
        using var server = new StorageServer();
        await server.SaveAsync("/bucket/a.bin", 1);

        var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = method == "PUT" ? new ByteArrayContent([2]) : null };
        var response = await server.NewClient(key: null).SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal([1], await server.ReadAsync("/bucket/a.bin"));
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("test-kex")]
    [InlineData("test-key2")]
    [InlineData("test-ke")]
    [InlineData("TEST-KEY")]
    public async Task WrongKeyIsRefused(string key)
    {
        using var server = new StorageServer();

        var response = await server.NewClient(key).GetAsync("/bucket", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("first-key")]
    [InlineData("second-key")]
    public async Task EveryConfiguredKeyOpensTheServer(string key)
    {
        using var server = new StorageServer(keys: ["first-key", "second-key"]);

        var response = await server.NewClient(key).GetAsync("/bucket", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(StorageServer.Key)]
    public async Task ServerWithoutConfiguredKeysRefusesEveryone(string? key)
    {
        using var server = new StorageServer(keys: [""]);

        var response = await server.NewClient(key).GetAsync("/bucket", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
