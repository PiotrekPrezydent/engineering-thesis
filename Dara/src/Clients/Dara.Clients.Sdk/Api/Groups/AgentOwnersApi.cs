using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Groups;

// the api keys, the agent configurations and the token usage of an account; a key never comes back from the server
public sealed class AgentOwnersApi
{
    private readonly DaraHttpClient _http;

    internal AgentOwnersApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<ApiKeyResponse>> GetApiKeysAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<ApiKeyResponse>>(AgentOwnerRoutes.ApiKeys(userId), cancellationToken);
    }

    public Task<AddApiKeyResponse> AddApiKeyAsync(Guid userId, string name, string providerName, string key,
        CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<AddApiKeyResponse>(HttpMethod.Post, AgentOwnerRoutes.ApiKeys(userId),
            new AddApiKeyRequest(name, providerName, key), cancellationToken);
    }

    // null leaves the field as it is
    public Task ChangeApiKeyAsync(Guid userId, Guid apiKeyId, string? name = null, string? key = null,
        CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Patch, AgentOwnerRoutes.ApiKey(userId, apiKeyId), new ChangeApiKeyRequest(name, key),
            cancellationToken);
    }

    // a key still used by a configuration is refused with agent_api_key_in_use
    public Task RemoveApiKeyAsync(Guid userId, Guid apiKeyId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Delete, AgentOwnerRoutes.ApiKey(userId, apiKeyId), null, cancellationToken);
    }

    public Task<ListResponse<AgentConfigurationResponse>> GetConfigurationsAsync(Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<AgentConfigurationResponse>>(AgentOwnerRoutes.AgentConfigurations(userId),
            cancellationToken);
    }

    public Task<AddAgentConfigurationResponse> AddConfigurationAsync(Guid userId, SaveAgentConfigurationRequest configuration,
        CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<AddAgentConfigurationResponse>(HttpMethod.Post, AgentOwnerRoutes.AgentConfigurations(userId),
            configuration, cancellationToken);
    }

    // the whole changed configuration
    public Task ChangeConfigurationAsync(Guid userId, Guid configurationId, SaveAgentConfigurationRequest configuration,
        CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Put, AgentOwnerRoutes.AgentConfiguration(userId, configurationId), configuration,
            cancellationToken);
    }

    public Task RemoveConfigurationAsync(Guid userId, Guid configurationId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Delete, AgentOwnerRoutes.AgentConfiguration(userId, configurationId), null,
            cancellationToken);
    }

    public Task<ListResponse<AgentUsageResponse>> GetUsageAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<AgentUsageResponse>>(AgentOwnerRoutes.AgentUsage(userId), cancellationToken);
    }
}
