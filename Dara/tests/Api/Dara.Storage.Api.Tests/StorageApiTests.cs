using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dara.Storage.Api.Tests;

public sealed class StorageApiTests : IDisposable
{
    private const string Key = "test-key";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "dara-storage-tests-" + Guid.NewGuid().ToString("N"));
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    public void Dispose()
    {
        foreach (var factory in _factories)
        {
            factory.Dispose();
        }

        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private HttpClient CreateClient(long? maxBytes = null, string? key = Key)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Storage:Root", _root);
            builder.UseSetting("Storage:ApiKeys:0", Key);
            if (maxBytes is not null)
            {
                builder.UseSetting("Storage:MaxObjectBytes", maxBytes.Value.ToString());
            }
        });
        _factories.Add(factory);

        var client = factory.CreateClient();
        if (key is not null)
        {
            client.DefaultRequestHeaders.Add("X-Api-Key", key);
        }

        return client;
    }

    private static ByteArrayContent Bytes(byte[] data)
    {
        var content = new ByteArrayContent(data);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return content;
    }

    private static string Etag(byte[] data) => $"\"{Convert.ToHexStringLower(SHA256.HashData(data))}\"";

    [Fact]
    public async Task Put_then_get_returns_same_bytes_and_etag()
    {
        var client = CreateClient();
        var data = "hello storage"u8.ToArray();

        var put = await client.PutAsync("/bucket/dir/file.bin", Bytes(data));
        var get = await client.GetAsync("/bucket/dir/file.bin");

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(Etag(data), put.Headers.ETag?.Tag);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(data, await get.Content.ReadAsByteArrayAsync());
        Assert.Equal(Etag(data), get.Headers.ETag?.Tag);
        Assert.Equal("application/octet-stream", get.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Head_returns_size_and_etag_without_body()
    {
        var client = CreateClient();
        var data = new byte[1234];
        Random.Shared.NextBytes(data);
        await client.PutAsync("/bucket/a.bin", Bytes(data));

        var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/bucket/a.bin"));

        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.Equal(data.Length, head.Content.Headers.ContentLength);
        Assert.Equal(Etag(data), head.Headers.ETag?.Tag);
        Assert.Empty(await head.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Delete_removes_object_and_missing_delete_is_204()
    {
        var client = CreateClient();
        await client.PutAsync("/bucket/a.bin", Bytes([1, 2, 3]));

        var first = await client.DeleteAsync("/bucket/a.bin");
        var get = await client.GetAsync("/bucket/a.bin");
        var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/bucket/a.bin"));
        var missing = await client.DeleteAsync("/bucket/never.bin");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Contains("NoSuchKey", await get.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, head.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, missing.StatusCode);
    }

    [Fact]
    public async Task Missing_key_header_is_401()
    {
        var client = CreateClient(key: null);

        var response = await client.GetAsync("/bucket/a.bin");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_key_is_401()
    {
        var client = CreateClient(key: "wrong");

        var response = await client.PutAsync("/bucket/a.bin", Bytes([1]));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/bucket/%2e%2e/b.bin")]
    [InlineData("/bucket/%2e%2e%2fb.bin")]
    [InlineData("/bucket/a//b.bin")]
    [InlineData("/Bucket/b.bin")]
    [InlineData("/bucket/B.bin")]
    [InlineData("/bucket/a%20b.bin")]
    public async Task Bad_names_are_400(string path)
    {
        var client = CreateClient();

        var response = await client.PutAsync(new Uri(path, UriKind.Relative), Bytes([1]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(File.Exists(Path.Combine(_root, "b.bin")));
    }

    [Fact]
    public async Task Too_large_object_is_413()
    {
        var client = CreateClient(maxBytes: 10);

        var response = await client.PutAsync("/bucket/big.bin", Bytes(new byte[11]));
        var get = await client.GetAsync("/bucket/big.bin");

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Put_overwrites_existing_object()
    {
        var client = CreateClient();
        await client.PutAsync("/bucket/a.bin", Bytes([1, 2, 3]));
        var second = new byte[] { 9, 8 };

        var put = await client.PutAsync("/bucket/a.bin", Bytes(second));
        var get = await client.GetAsync("/bucket/a.bin");

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(second, await get.Content.ReadAsByteArrayAsync());
        Assert.Equal(Etag(second), get.Headers.ETag?.Tag);
    }
}
