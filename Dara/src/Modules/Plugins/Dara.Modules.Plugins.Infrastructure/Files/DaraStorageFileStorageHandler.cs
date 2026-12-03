using System.Net;
using System.Text.Json;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.Infrastructure.Files;

// Dara.Storage.Api: the url of the server is its bucket (http://localhost:5290/dara-plugins), a file is
// <url>/<container path>/<remote file name>, the api key of the auth config goes in the X-Api-Key header
public sealed class DaraStorageFileStorageHandler : IFileStorageHandler
{
    public const string Type = "dara-storage";

    private const string ApiKeyHeader = "X-Api-Key";

    private readonly HttpClient _http;

    // the host gives one client for the life of the process, tests a client of the storage api in memory
    public DaraStorageFileStorageHandler(HttpClient http)
    {
        _http = http;
    }

    public string TypeName => Type;

    public async Task UploadAsync(FileStorageServerInfo server, StoredFileLocation location, Stream content, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Put, server, location);
        request.Content = new StreamContent(content);

        using var response = await SendAsync(server, request, cancellationToken);
        EnsureSuccess(server, response, "upload");
    }

    public async Task<Stream?> OpenAsync(FileStorageServerInfo server, StoredFileLocation location, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Get, server, location);

        using var response = await SendAsync(server, request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        EnsureSuccess(server, response, "download");

        // files are small (Plugins:MaxUploadBytes), so the bytes are read before the response goes
        var buffer = new MemoryStream();
        await response.Content.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;

        return buffer;
    }

    public async Task DeleteAsync(FileStorageServerInfo server, StoredFileLocation location, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Delete, server, location);

        using var response = await SendAsync(server, request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            EnsureSuccess(server, response, "delete");
        }
    }

    private static HttpRequestMessage Request(HttpMethod method, FileStorageServerInfo server, StoredFileLocation location)
    {
        var key = string.Join('/', location.Key.Split('/').Select(Uri.EscapeDataString));
        var request = new HttpRequestMessage(method, new Uri($"{server.Url.TrimEnd('/')}/{key}"));

        if (ApiKeyOf(server) is { } apiKey)
        {
            request.Headers.Add(ApiKeyHeader, apiKey);
        }

        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(FileStorageServerInfo server, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new FileStorageUnavailableException(server.Name, exception.Message, exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new FileStorageUnavailableException(server.Name, "no answer in time", exception);
        }
    }

    private static void EnsureSuccess(FileStorageServerInfo server, HttpResponseMessage response, string action)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new FileStorageUnavailableException(server.Name, $"{action} answered {(int)response.StatusCode} {response.ReasonPhrase}");
        }
    }

    // {"apiKey":"..."}; no key sends no header
    private static string? ApiKeyOf(FileStorageServerInfo server)
    {
        using var config = JsonDocument.Parse(string.IsNullOrWhiteSpace(server.AuthConfig) ? "{}" : server.AuthConfig);

        return config.RootElement.ValueKind == JsonValueKind.Object
               && config.RootElement.TryGetProperty("apiKey", out var key)
               && key.ValueKind == JsonValueKind.String
            ? key.GetString()
            : null;
    }
}
