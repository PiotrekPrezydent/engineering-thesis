namespace Dara.Contracts.Groups.Responses;

public record AgentConfigurationResponse(
    Guid AgentConfigurationId,
    string Name,
    string ProviderName,
    string ModelName,
    Guid? ApiKeyId,
    string? Endpoint,
    string SystemPrompt);
