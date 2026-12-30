namespace Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;

public record AgentConfigurationDto(
    Guid AgentConfigurationId,
    string Name,
    string ProviderName,
    string ModelName,
    Guid? ApiKeyId,
    string? Endpoint,
    string SystemPrompt);
