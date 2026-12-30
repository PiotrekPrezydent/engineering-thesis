using System.Net.Http.Json;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Routes;

namespace Dara.Measurements.Servers;

// what the server allows only to a person signed in to the panel and never to a device: codes for new devices, the api
// keys and the models of the account. The cookie of the panel is Secure, so over http it is sent by hand
public sealed class Panel : IDisposable
{
    private readonly HttpClient _http;

    public Panel(Uri server)
    {
        _http = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = server };
        _http.DefaultRequestHeaders.Add("Origin", server.GetLeftPart(UriPartial.Authority));
    }

    public async Task SignInAsync(string login, string password, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(AuthRoutes.AccountLogin, new { login, password }, cancellationToken);
        await CheckAsync(response, cancellationToken);
        _http.DefaultRequestHeaders.Add("Cookie", string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';', 2)[0])));
    }

    public async Task<string> RegistrationCodeAsync(CancellationToken cancellationToken)
    {
        return (await PostAsync<Code>(ClientRoutes.RegistrationCodes, null, cancellationToken)).Value;
    }

    public Task<ListResponse<ApiKeyResponse>> ApiKeysAsync(Guid userId, CancellationToken cancellationToken)
    {
        return GetAsync<ApiKeyResponse>(AgentOwnerRoutes.ApiKeys(userId), cancellationToken);
    }

    public async Task<Guid> AddApiKeyAsync(Guid userId, AddApiKeyRequest key, CancellationToken cancellationToken)
    {
        return (await PostAsync<AddApiKeyResponse>(AgentOwnerRoutes.ApiKeys(userId), key, cancellationToken)).ApiKeyId;
    }

    public async Task ChangeApiKeyAsync(Guid userId, Guid apiKeyId, ChangeApiKeyRequest key, CancellationToken cancellationToken)
    {
        using var response = await _http.PatchAsJsonAsync(AgentOwnerRoutes.ApiKey(userId, apiKeyId), key, cancellationToken);
        await CheckAsync(response, cancellationToken);
    }

    public Task<ListResponse<AgentConfigurationResponse>> ConfigurationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        return GetAsync<AgentConfigurationResponse>(AgentOwnerRoutes.AgentConfigurations(userId), cancellationToken);
    }

    public async Task<Guid> AddConfigurationAsync(Guid userId, SaveAgentConfigurationRequest configuration, CancellationToken cancellationToken)
    {
        return (await PostAsync<AddAgentConfigurationResponse>(AgentOwnerRoutes.AgentConfigurations(userId), configuration, cancellationToken)).AgentConfigurationId;
    }

    public void Dispose()
    {
        _http.Dispose();
    }

    private async Task<ListResponse<T>> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(path, cancellationToken);
        await CheckAsync(response, cancellationToken);
        return (await response.Content.ReadFromJsonAsync<ListResponse<T>>(cancellationToken))!;
    }

    private async Task<T> PostAsync<T>(string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync(path, body is null ? null : JsonContent.Create(body), cancellationToken);
        await CheckAsync(response, cancellationToken);
        return (await response.Content.ReadFromJsonAsync<T>(cancellationToken))!;
    }

    private static async Task CheckAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{response.RequestMessage?.RequestUri?.AbsolutePath} refused ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync(cancellationToken)}");
    }

    private sealed record Code([property: System.Text.Json.Serialization.JsonPropertyName("code")] string Value);
}
