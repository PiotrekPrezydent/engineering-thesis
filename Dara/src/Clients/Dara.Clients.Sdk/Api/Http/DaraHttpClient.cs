using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dara.Clients.Sdk.Session;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Http;

// the core of every request of the http api: the access token of the session, X-Act-As when the caller acts for another
// client, json in and out; a refusal is a DaraApiException read by ProblemReader, member_not_ready, concurrency_conflict
// and too_many_requests are tried again by RetryPolicy, and a 401 to a token that was valid here gets one forced refresh
// of the session and one repeat
internal sealed class DaraHttpClient
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly ClientSession _session;

    // the http client has the base address of the server
    public DaraHttpClient(HttpClient http, ClientSession session, Guid? actingClientId = null)
    {
        _http = http;
        _session = session;
        ActingClientId = actingClientId;
    }

    // the client the requests act for, null for the client of the session itself
    public Guid? ActingClientId { get; }

    // the same session and connection, every request with X-Act-As
    public DaraHttpClient ActingAs(Guid clientId)
    {
        return new DaraHttpClient(_http, _session, clientId);
    }

    public async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(HttpMethod.Get, path, null, false, cancellationToken);
        return await ReadAsync<T>(response, cancellationToken);
    }

    // only for a route where 404 means "none" (a run the caller may not read, a file the server does not give)
    public async Task<T?> GetOrNullAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        using var response = await SendCoreAsync(HttpMethod.Get, path, null, true, cancellationToken);
        return response.StatusCode == HttpStatusCode.NotFound ? null : await ReadAsync<T>(response, cancellationToken);
    }

    // a command without an answer body (204)
    public async Task SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(method, path, JsonBody(body), false, cancellationToken);
    }

    // a command with an answer body (200 or 201)
    public async Task<T> SendForAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(method, path, JsonBody(body), false, cancellationToken);
        return await ReadAsync<T>(response, cancellationToken);
    }

    // the bytes of a file, null at 404
    public async Task<byte[]?> DownloadAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(HttpMethod.Get, path, null, true, cancellationToken);
        return response.StatusCode == HttpStatusCode.NotFound
            ? null
            : await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    // a form with text fields and one file (the names of PluginFormFields); a field without a value is left out
    public async Task<T> PostMultipartAsync<T>(string path, IReadOnlyList<KeyValuePair<string, string?>> fields, string fileField,
        byte[] file, string fileName, CancellationToken cancellationToken)
    {
        HttpContent Form()
        {
            var form = new MultipartFormDataContent();
            foreach (var (name, value) in fields)
            {
                if (value is not null)
                    form.Add(new StringContent(value), name);
            }

            var content = new ByteArrayContent(file);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(content, fileField, fileName);
            return form;
        }

        using var response = await SendCoreAsync(HttpMethod.Post, path, Form, false, cancellationToken);
        return await ReadAsync<T>(response, cancellationToken);
    }

    private static Func<HttpContent>? JsonBody(object? body)
    {
        return body is null ? null : () => JsonContent.Create(body, body.GetType(), options: JsonOptions);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
               ?? throw new DaraApiException(response.StatusCode, detail: "the answer has no body");
    }

    // the content is made again for every try, a sent content cannot be sent twice
    private async Task<HttpResponseMessage> SendCoreAsync(HttpMethod method, string path, Func<HttpContent>? content,
        bool notFoundIsAnswer, CancellationToken cancellationToken)
    {
        for (var retries = 0; ; retries++)
        {
            var response = await SendSignedAsync(method, path, content, cancellationToken);
            if (response.IsSuccessStatusCode || notFoundIsAnswer && response.StatusCode == HttpStatusCode.NotFound)
                return response;

            DaraApiException problem;
            using (response)
                problem = await ProblemReader.ReadAsync(response, cancellationToken);

            var delay = RetryPolicy.NextDelay(problem, retries);
            if (delay is null)
                throw problem;

            await Task.Delay(delay.Value, cancellationToken);
        }
    }

    // a revoked client keeps a valid access token until it expires: its 401 forces a refresh, which the server refuses,
    // so the session ends at once; a refresh of another request in the meantime is used instead
    private async Task<HttpResponseMessage> SendSignedAsync(HttpMethod method, string path, Func<HttpContent>? content,
        CancellationToken cancellationToken)
    {
        var token = await _session.GetAccessTokenAsync(cancellationToken);
        var response = await SendOnceAsync(method, path, content, token, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized || token is null)
            return response;

        var refreshed = await _session.ForceRefreshAsync(token, cancellationToken);
        if (refreshed is null)
            return response;

        response.Dispose();
        return await SendOnceAsync(method, path, content, refreshed, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpMethod method, string path, Func<HttpContent>? content,
        string? token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (ActingClientId is { } actingClientId)
            request.Headers.Add(ApiHeaders.ActAs, actingClientId.ToString());
        if (content is not null)
            request.Content = content();

        return await _http.SendAsync(request, cancellationToken);
    }
}
