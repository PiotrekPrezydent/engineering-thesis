namespace Dara.Contracts.Groups.Responses;

// the tokens of all runs paid by the account with one configuration, key and model
public record AgentUsageResponse(
    Guid AgentConfigurationId,
    Guid? ApiKeyId,
    string ProviderName,
    string ModelName,
    int RunCount,
    long InputTokens,
    long OutputTokens);
