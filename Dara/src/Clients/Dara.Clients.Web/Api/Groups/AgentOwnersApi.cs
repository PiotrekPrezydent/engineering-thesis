using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;

namespace Dara.Clients.Web.Api.Groups;

// the agent settings of an account (the user of AccountSession): api keys, agent configurations and token usage;
// a key is only written, no answer carries it
public sealed class AgentOwnersApi(PanelHttp http)
{
    public Task<ApiResult<List<ApiKeyResponse>>> GetApiKeysAsync(Guid userId, CancellationToken cancellation = default)
        => http.GetListAsync<ApiKeyResponse>(AgentOwnerRoutes.ApiKeys(userId), cancellation);

    public Task<ApiResult<AddApiKeyResponse>> AddApiKeyAsync(Guid userId, AddApiKeyRequest request, CancellationToken cancellation = default)
        => http.PostAsync<AddApiKeyResponse>(AgentOwnerRoutes.ApiKeys(userId), request, cancellation);

    // a new name, a new key or both
    public Task<ApiResult> ChangeApiKeyAsync(Guid userId, Guid apiKeyId, ChangeApiKeyRequest request, CancellationToken cancellation = default)
        => http.PatchAsync(AgentOwnerRoutes.ApiKey(userId, apiKeyId), request, cancellation);

    // 409 agent_api_key_in_use
    public Task<ApiResult> RemoveApiKeyAsync(Guid userId, Guid apiKeyId, CancellationToken cancellation = default)
        => http.DeleteAsync(AgentOwnerRoutes.ApiKey(userId, apiKeyId), cancellation);

    public Task<ApiResult<List<AgentConfigurationResponse>>> GetConfigurationsAsync(Guid userId, CancellationToken cancellation = default)
        => http.GetListAsync<AgentConfigurationResponse>(AgentOwnerRoutes.AgentConfigurations(userId), cancellation);

    public Task<ApiResult<AddAgentConfigurationResponse>> AddConfigurationAsync(Guid userId, SaveAgentConfigurationRequest request,
        CancellationToken cancellation = default)
        => http.PostAsync<AddAgentConfigurationResponse>(AgentOwnerRoutes.AgentConfigurations(userId), request, cancellation);

    // the whole configuration is replaced
    public Task<ApiResult> ChangeConfigurationAsync(Guid userId, Guid configurationId, SaveAgentConfigurationRequest request,
        CancellationToken cancellation = default)
        => http.PutAsync(AgentOwnerRoutes.AgentConfiguration(userId, configurationId), request, cancellation);

    public Task<ApiResult> RemoveConfigurationAsync(Guid userId, Guid configurationId, CancellationToken cancellation = default)
        => http.DeleteAsync(AgentOwnerRoutes.AgentConfiguration(userId, configurationId), cancellation);

    public Task<ApiResult<List<AgentUsageResponse>>> GetUsageAsync(Guid userId, CancellationToken cancellation = default)
        => http.GetListAsync<AgentUsageResponse>(AgentOwnerRoutes.AgentUsage(userId), cancellation);
}
