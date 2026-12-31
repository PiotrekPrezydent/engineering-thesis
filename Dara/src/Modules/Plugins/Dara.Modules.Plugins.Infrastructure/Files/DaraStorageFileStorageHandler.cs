using System.Net;
using System.Text.Json;
using Dara.Modules.Plugins.Application.Files;

namespace Dara.Modules.Plugins.Infrastructure.Files;

// Dara.Storage.Api: the url of the server is its bucket (http://localhost:5290/dara-plugins), a file is <url>/<file key> and
// the url itself lists the files, ?skip=<folder>/ without that folder; the api key of the auth config goes in the X-Api-Key header
internal sealed class DaraStorageFileStorageHandler : IFileStorageHandler
{
    public const string TypeName = "dara-storage";

    private const string ApiKeyHeader = "X-Api-Key";

    // an answer without a key or a hash is not a list of files
    private static readonly JsonSerializerOptions ListOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    private readonly HttpClient _http;

    // the host gives one client for the life of the process, tests a client of the storage api in memory
    public DaraStorageFileStorageHandler(HttpClient http)
    {
        _http = http;
    }

    public string ServerTypeName => TypeName;

    // [{"fileKey":"...","hash":"..."}], keys are relative to the url
    public async Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServerInfo server, string skippedFolder, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Get, server, query: $"?skip={Uri.EscapeDataString(skippedFolder)}");

        using var response = await SendAsync(server, request, cancellationToken);
        EnsureSuccess(server, response, "list");

        try
        {
            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var files = JsonSerializer.Deserialize<List<StoredFile?>>(content, ListOptions) ?? [];

            // the serializer lets a null into a list
            return files.Contains(null) ? throw new JsonException("a file of the list is null") : files.OfType<StoredFile>().ToList();
        }
        catch (JsonException exception)
        {
            // something else answers at the url
            throw new FileStorageUnavailableException(server.Name, "list answered with something else than files", exception);
        }
    }

    public async Task UploadAsync(FileStorageServerInfo server, string fileKey, Stream content, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Put, server, fileKey);
        request.Content = new StreamContent(content);

        using var response = await SendAsync(server, request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
        {
            throw new FileTooLargeForStorageException(server.Name);
        }

        EnsureSuccess(server, response, "upload");
    }

    // the body is read as the caller reads the stream, never buffered here; disposing the stream ends the response
    public async Task<Stream?> OpenAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Get, server, fileKey);

        var response = await SendAsync(server, request, cancellationToken, HttpCompletionOption.ResponseHeadersRead);
        try
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                response.Dispose();
                return null;
            }

            EnsureSuccess(server, response, "download");

            var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            return new ResponseStream(server.Name, response, body);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    public async Task DeleteAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default)
    {
        using var request = Request(HttpMethod.Delete, server, fileKey);

        using var response = await SendAsync(server, request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            EnsureSuccess(server, response, "delete");
        }
    }

    // without a key the request is about the server itself
    private static HttpRequestMessage Request(HttpMethod method, FileStorageServerInfo server, string? fileKey = null, string? query = null)
    {
        var url = server.Url.TrimEnd('/');
        if (fileKey is not null)
        {
            url = $"{url}/{string.Join('/', fileKey.Split('/').Select(Uri.EscapeDataString))}";
        }

        var request = new HttpRequestMessage(method, new Uri(url + query));
        if (ApiKeyOf(server) is { } apiKey)
        {
            request.Headers.Add(ApiKeyHeader, apiKey);
        }

        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(FileStorageServerInfo server, HttpRequestMessage request, CancellationToken cancellationToken,
        HttpCompletionOption completion = HttpCompletionOption.ResponseContentRead)
    {
        try
        {
            return await _http.SendAsync(request, completion, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new FileStorageUnavailableException(server.Name, "no connection", exception);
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
            throw new FileStorageUnavailableException(server.Name, $"{action} answered {(int)response.StatusCode}");
        }
    }

    // {"apiKey":"..."}; no key sends no header
    private static string? ApiKeyOf(FileStorageServerInfo server)
    {
        using var config = JsonDocument.Parse(server.AuthConfig);

        return config.RootElement.TryGetProperty("apiKey", out var key) && key.ValueKind == JsonValueKind.String ? key.GetString() : null;
    }
}
