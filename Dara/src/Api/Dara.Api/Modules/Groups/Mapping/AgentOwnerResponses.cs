using Dara.Contracts.Groups.Responses;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;

namespace Dara.Api.Modules.Groups.Mapping;

// never the key itself
public static class AgentOwnerResponses
{
    public static ApiKeyResponse ToResponse(this ApiKeyDto key)
    {
        return new ApiKeyResponse(key.ApiKeyId, key.Name, key.ProviderName);
    }

    public static AgentConfigurationResponse ToResponse(this AgentConfigurationDto configuration)
    {
        return new AgentConfigurationResponse(configuration.AgentConfigurationId, configuration.Name, configuration.ProviderName,
            configuration.ModelName, configuration.ApiKeyId, configuration.Endpoint, configuration.SystemPrompt);
    }

    public static AgentUsageResponse ToResponse(this AgentUsageDto usage)
    {
        return new AgentUsageResponse(usage.AgentConfigurationId, usage.ApiKeyId, usage.ProviderName, usage.ModelName, usage.RunCount,
            usage.InputTokens, usage.OutputTokens);
    }
}
