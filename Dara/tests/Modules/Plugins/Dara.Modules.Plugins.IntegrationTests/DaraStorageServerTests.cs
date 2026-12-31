using System.Net;
using System.Net.Sockets;
using System.Text;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Infrastructure.Files;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests;

// the client of a file server of the type dara-storage; whatever goes wrong there, the caller always reads the same text,
// otherwise an address given by an account would show what answers in the network of the host
public class DaraStorageServerTests
{
    private const string Unavailable = "The file storage server is unavailable";

    [Fact]
    public async Task FilesAreListedReadAndDeletedWithTheKeyOfTheServer()
    {
        await using var server = new LoopbackServer(request => request.Split(' ') switch
        {
            ["GET", "/bucket?skip=users%2F", _] => LoopbackServer.Answer("200 OK", """[{ "fileKey": "home/my lamp.dll", "hash": "ab12" }]"""),
            ["GET", "/bucket/home/my%20lamp.dll", _] => LoopbackServer.Answer("200 OK", "content"),
            ["DELETE", "/bucket/home/my%20lamp.dll", _] => LoopbackServer.Answer("204 No Content"),
            _ => LoopbackServer.Answer("500 Internal Server Error")
        });
        using var http = Client();
        var handler = new DaraStorageFileStorageHandler(http);
        var info = Info(server.Port);

        Assert.Equal([new StoredFile("home/my lamp.dll", "ab12")], await handler.ListAsync(info, "users/", Token));
        Assert.Equal("content", await ReadAsync(handler, info, "home/my lamp.dll"));
        await handler.DeleteAsync(info, "home/my lamp.dll", Token);

        Assert.Equal(3, server.Requests.Count);
        Assert.All(server.Requests, r => Assert.Contains("X-Api-Key: not-a-real-key", r));
    }

    [Fact]
    public async Task FileTheServerDoesNotHaveIsNoError()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("404 Not Found"));
        using var http = Client();
        var handler = new DaraStorageFileStorageHandler(http);

        Assert.Null(await handler.OpenAsync(Info(server.Port), "lamp.dll", Token));
        await handler.DeleteAsync(Info(server.Port), "lamp.dll", Token);
    }

    [Fact]
    public async Task ClosedPortIsUnavailable()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await AssertEveryRequestIsUnavailableAsync(port);
    }

    [Theory]
    [InlineData("500 Internal Server Error")]
    [InlineData("401 Unauthorized")]
    [InlineData("302 Found")]
    public async Task ErrorOfTheServerIsUnavailable(string status)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer(status, "secret of the network"));

        await AssertEveryRequestIsUnavailableAsync(server.Port);
    }

    // the server works, only the file does not fit, so nobody should try again later
    [Fact]
    public async Task FileTheServerFindsTooLargeIsNotCalledUnavailable()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("413 Payload Too Large", "secret of the network"));
        using var http = Client();
        var handler = new DaraStorageFileStorageHandler(http);

        var refused = await Assert.ThrowsAsync<FileTooLargeForStorageException>(
            () => handler.UploadAsync(Info(server.Port), "lamp.dll", new MemoryStream(), Token));

        Assert.Equal("The file is larger than the file storage server takes", refused.Message);
    }

    [Theory]
    [InlineData("<html></html>")]
    [InlineData("{}")]
    [InlineData("""[{ "fileKey": "lamp.dll" }]""")]
    [InlineData("""[{ "fileKey": null, "hash": "ab12" }]""")]
    [InlineData("[null]")]
    public async Task AnswerThatIsNoListOfFilesIsUnavailable(string body)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", body));
        using var http = Client();

        await AssertUnavailableAsync(() => new DaraStorageFileStorageHandler(http).ListAsync(Info(server.Port), "users/", Token));
    }

    [Fact]
    public async Task DownloadThatBreaksOffIsUnavailable()
    {
        await using var server = new LoopbackServer(_ => Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 1000\r\nConnection: close\r\n\r\nhalf"));
        using var http = Client();

        await AssertUnavailableAsync(() => ReadAsync(new DaraStorageFileStorageHandler(http), Info(server.Port), "lamp.dll"));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // tests of the outbound addresses change the proxy of the process
    private static HttpClient Client() => new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false });

    private static FileStorageServerInfo Info(int port)
    {
        return new FileStorageServerInfo(Guid.NewGuid(), "Files", DaraStorageFileStorageHandler.TypeName, $"http://127.0.0.1:{port}/bucket", """{ "apiKey": "not-a-real-key" }""");
    }

    private static async Task<string> ReadAsync(DaraStorageFileStorageHandler handler, FileStorageServerInfo server, string fileKey)
    {
        await using var stream = await handler.OpenAsync(server, fileKey, Token);
        using var bytes = new MemoryStream();
        await stream!.CopyToAsync(bytes, Token);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static async Task AssertEveryRequestIsUnavailableAsync(int port)
    {
        using var http = Client();
        var handler = new DaraStorageFileStorageHandler(http);
        var server = Info(port);

        await AssertUnavailableAsync(() => handler.ListAsync(server, "users/", Token));
        await AssertUnavailableAsync(() => handler.OpenAsync(server, "lamp.dll", Token));
        await AssertUnavailableAsync(() => handler.UploadAsync(server, "lamp.dll", new MemoryStream(), Token));
        await AssertUnavailableAsync(() => handler.DeleteAsync(server, "lamp.dll", Token));
    }

    private static async Task AssertUnavailableAsync(Func<Task> request)
    {
        Assert.Equal(Unavailable, (await Assert.ThrowsAsync<FileStorageUnavailableException>(request)).Message);
    }
}
