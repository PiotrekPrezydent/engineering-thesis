using System.Net;
using System.Net.Http.Json;

namespace Dara.DevTools.Clients;

// a client of the account panel: sign in with the login and password of an account, list the clients of the account,
// issue registration and login codes, upload a plugin. The cookie of the panel is Secure, so over http it is sent by
// hand; a change with that cookie must come from the panel (Origin of the host, PanelOriginMiddleware) and an upload
// needs the antiforgery token of the panel too
public sealed class PanelApi : IDisposable
{
    private readonly HttpClient _http;
    private readonly Dictionary<string, string> _cookies = new();

    public PanelApi(Uri server)
    {
        _http = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = server };
        _http.DefaultRequestHeaders.Add("Origin", server.GetLeftPart(UriPartial.Authority));
    }

    public sealed record AccountClient(Guid ClientId, string Name, string Kind, bool IsRevoked);

    public sealed record PluginSummary(Guid Id, string Name);

    private sealed record ListResponse<T>(List<T> Items);

    private sealed record CodeResponse(string Code, DateTime ExpiresAt);

    private sealed record AntiforgeryToken(string RequestToken, string FormFieldName, string? HeaderName);

    // false when the login or the password is refused; InvalidOperationException with the answer for any other refusal
    // (too many attempts, a wrong host), HttpRequestException when the server does not answer
    public async Task<bool> SignInAsync(string login, string password)
    {
        using var response = await _http.PostAsJsonAsync("/auth/account/login", new { login, password });
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return false;

        await EnsureSuccessAsync(response, "/auth/account/login");
        Remember(response);
        return true;
    }

    public async Task<IReadOnlyList<AccountClient>> GetClientsAsync()
    {
        return (await _http.GetFromJsonAsync<ListResponse<AccountClient>>("/clients"))?.Items ?? [];
    }

    public Task<string> RegistrationCodeAsync()
    {
        return CodeAsync("/clients/registration-codes");
    }

    public Task<string> LoginCodeAsync(Guid clientId)
    {
        return CodeAsync($"/clients/{clientId}/login-codes");
    }

    public async Task<IReadOnlyList<PluginSummary>> GetPluginsAsync()
    {
        return (await _http.GetFromJsonAsync<ListResponse<PluginSummary>>("/plugins"))?.Items ?? [];
    }

    // a new plugin, or a new release of the plugin of that name the account already sees; the documentation is the json
    // of <plugin>.documentation.json. Returns what happened
    public async Task<string> UploadPluginAsync(string name, string dllPath, string? documentationJson)
    {
        var existing = (await GetPluginsAsync()).FirstOrDefault(p => p.Name == name);
        var token = await AntiforgeryAsync();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(await File.ReadAllBytesAsync(dllPath)), "file", Path.GetFileName(dllPath));
        if (documentationJson is not null)
            form.Add(new StringContent(documentationJson), "documentation");
        if (existing is null)
            form.Add(new StringContent(name), "name");
        if (token.HeaderName is null)
            form.Add(new StringContent(token.RequestToken), token.FormFieldName);

        var path = existing is null ? "/plugins" : $"/plugins/{existing.Id}/releases";
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = form };
        if (token.HeaderName is not null)
            request.Headers.Add(token.HeaderName, token.RequestToken);

        using var response = await _http.SendAsync(request);
        await EnsureSuccessAsync(response, path);
        return existing is null ? $"plugin {name} added" : $"new release of {name}";
    }

    public void Dispose()
    {
        _http.Dispose();
    }

    // name=value pairs of the Set-Cookie headers, without their attributes
    public static string CookieHeader(IEnumerable<string> setCookies)
    {
        return string.Join("; ", setCookies.Select(c => c.Split(';', 2)[0].Trim()));
    }

    private async Task<AntiforgeryToken> AntiforgeryAsync()
    {
        using var response = await _http.GetAsync("/account/antiforgery");
        await EnsureSuccessAsync(response, "/account/antiforgery");
        Remember(response);
        return await response.Content.ReadFromJsonAsync<AntiforgeryToken>()
            ?? throw new InvalidOperationException("/account/antiforgery returned no token");
    }

    // the cookies of a response join the ones of earlier responses
    private void Remember(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
            return;

        foreach (var pair in CookieHeader(values).Split("; ", StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            _cookies[parts[0]] = parts.Length == 2 ? parts[1] : "";
        }

        _http.DefaultRequestHeaders.Remove("Cookie");
        _http.DefaultRequestHeaders.Add("Cookie", string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}")));
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string path)
    {
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{path} refused ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");
    }

    private async Task<string> CodeAsync(string path)
    {
        using var response = await _http.PostAsync(path, null);
        await EnsureSuccessAsync(response, path);
        var code = await response.Content.ReadFromJsonAsync<CodeResponse>();
        return code?.Code ?? throw new InvalidOperationException($"{path} returned no code");
    }
}
