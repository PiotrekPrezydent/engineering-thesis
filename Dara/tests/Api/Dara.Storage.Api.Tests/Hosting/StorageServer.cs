using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dara.Storage.Api.Tests.Hosting;

// the server in memory over its own temporary folder, called with a valid key unless a test says otherwise
public sealed class StorageServer : IDisposable
{
    public const string Key = "test-key";
    public const string PluginsBucket = "plugins";

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _folder;

    // the root of the objects is <folder>/files, relative to the content root like in a configuration file
    // onNetwork listens on a free port like the real program, with the limits of kestrel
    public StorageServer(long? maxBytes = null, string[]? keys = null, string? folder = null, bool onNetwork = false)
    {
        _folder = folder ?? NewFolder();
        Root = Path.Combine(_folder, "files");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseContentRoot(_folder);
            builder.UseSetting("Storage:Root", "files");
            builder.UseSetting("Storage:PluginsBucket", PluginsBucket);
            foreach (var (index, key) in (keys ?? [Key]).Index())
                builder.UseSetting($"Storage:ApiKeys:{index}", key);

            if (maxBytes is not null)
                builder.UseSetting("Storage:MaxObjectBytes", maxBytes.Value.ToString());
        });
        if (onNetwork)
        {
            _factory.UseKestrel(0);
            _factory.StartServer();
        }

        Client = NewClient(Key);
    }

    public HttpClient Client { get; }

    public string Root { get; }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static string NewFolder()
    {
        return Directory.CreateTempSubdirectory("dara-storage-tests-").FullName;
    }

    // null sends no key at all
    public HttpClient NewClient(string? key)
    {
        // following redirects would buffer every upload and give it a content length
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false,
            BaseAddress = _factory.ClientOptions.BaseAddress
        });
        if (key is not null)
            client.DefaultRequestHeaders.Add("X-Api-Key", key);

        return client;
    }

    public Task<HttpResponseMessage> PutAsync(string path, params byte[] content)
    {
        return Client.PutAsync(new Uri(path, UriKind.Relative), new ByteArrayContent(content), Cancellation);
    }

    // without a content length, so the server learns the size only while it reads
    public Task<HttpResponseMessage> PutChunkedAsync(string path, params byte[] content)
    {
        return Client.PutAsync(new Uri(path, UriKind.Relative), new ChunkedContent(content), Cancellation);
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path)
    {
        return Client.SendAsync(new HttpRequestMessage(method, new Uri(path, UriKind.Relative)), Cancellation);
    }

    // the path exactly as written; a client would resolve "." and ".." before it sends them
    public async Task<int> SendRawAsync(HttpMethod method, string path)
    {
        var context = await _factory.Server.SendAsync(request =>
        {
            request.Request.Method = method.Method;
            request.Request.Path = path;
            request.Request.Headers["X-Api-Key"] = Key;
        }, Cancellation);

        return context.Response.StatusCode;
    }

    public async Task SaveAsync(string path, params byte[] content)
    {
        using var response = await PutAsync(path, content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public Task<byte[]> ReadAsync(string path)
    {
        return Client.GetByteArrayAsync(new Uri(path, UriKind.Relative), Cancellation);
    }

    public async Task<IReadOnlyDictionary<string, string>> ListAsync(string bucket)
    {
        var files = await Client.GetFromJsonAsync<List<ListedFile>>($"/{bucket}", Cancellation);
        return files!.ToDictionary(file => file.FileKey, file => file.Hash);
    }

    public string[] FilesOnTheDisk()
    {
        return Directory.Exists(Root) ? Directory.GetFiles(Root, "*", SearchOption.AllDirectories) : [];
    }

    // the title is the code of the refusal; the text must not tell where the files of the server lie
    public async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string title)
    {
        var text = await response.Content.ReadAsStringAsync(Cancellation);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains($"\"title\":\"{title}\"", text);
        Assert.DoesNotContain(Path.GetFileName(_folder), text);
    }

    public static string Hash(params byte[] content)
    {
        return Convert.ToHexStringLower(SHA256.HashData(content));
    }

    public static string ETag(params byte[] content)
    {
        return $"\"{Hash(content)}\"";
    }

    public void Stop()
    {
        _factory.Dispose();
    }

    public void Dispose()
    {
        Stop();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private sealed record ListedFile(string FileKey, string Hash);

    private sealed class ChunkedContent(byte[] content) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            return stream.WriteAsync(content).AsTask();
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
