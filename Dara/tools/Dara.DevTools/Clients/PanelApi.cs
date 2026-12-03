using System.Net.Http.Json;

namespace Dara.DevTools.Clients;

// a client of the account panel as Dara/scripts/run-client.ps1 uses it: sign in with the seed password, list the
// clients of the account, issue registration and login codes. The cookie of the panel is Secure, so over http it is
// sent by hand
public sealed class PanelApi : IDisposable
{
    private readonly HttpClient _http;

    public PanelApi(Uri server)
    {
        _http = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = server };
    }

    public sealed record AccountClient(Guid ClientId, string Name, string ClientType, bool IsRevoked);

    private sealed record CodeResponse(string Code);

    // false when the account or the password is refused; HttpRequestException when the server does not answer
    public async Task<bool> SignInAsync(string account, string password)
    {
        using var response = await _http.PostAsJsonAsync("/auth/login", new { login = account, password });
        if (!response.IsSuccessStatusCode)
            return false;

        var cookie = CookieHeader(response.Headers.TryGetValues("Set-Cookie", out var values) ? values : []);
        _http.DefaultRequestHeaders.Remove("Cookie");
        _http.DefaultRequestHeaders.Add("Cookie", cookie);
        return true;
    }

    public async Task<IReadOnlyList<AccountClient>> GetClientsAsync()
    {
        return await _http.GetFromJsonAsync<List<AccountClient>>("/account/clients") ?? [];
    }

    public Task<string> RegistrationCodeAsync()
    {
        return CodeAsync("/account/clients/registration-code");
    }

    public Task<string> LoginCodeAsync(Guid clientId)
    {
        return CodeAsync($"/account/clients/{clientId}/login-code");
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

    private async Task<string> CodeAsync(string path)
    {
        using var response = await _http.PostAsync(path, null);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{path} refused ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");

        var code = await response.Content.ReadFromJsonAsync<CodeResponse>();
        return code?.Code ?? throw new InvalidOperationException($"{path} returned no code");
    }
}
