namespace Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;

// the tokens of all runs paid by the account with one configuration, key and model
public record AgentUsageDto(
    Guid AgentConfigurationId,
    Guid? ApiKeyId,
    string ProviderName,
    string ModelName,
    int RunCount,
    long InputTokens,
    long OutputTokens);
