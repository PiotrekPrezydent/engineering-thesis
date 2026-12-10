using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Domain.AgentRuns;

// the configuration as it was when the run started; only the id of the key, the key itself is read when the model is called
public record AgentConfigurationSnapshot(
    UserId AgentOwnerId,
    AgentConfigurationId ConfigurationId,
    ApiKeyId? ApiKeyId,
    string ProviderName,
    string ModelName,
    Uri? Endpoint,
    string SystemPrompt) : IValueObject;
