namespace Dara.Contracts.Groups.Requests;

// a new configuration or the whole changed one; the api key is of the same account and provider, a local model server
// has an endpoint instead; the system prompt is added to the planning prompt of the server. The
// lengths are in AgentSettingsLimits
public record SaveAgentConfigurationRequest(
    string Name,
    string ProviderName,
    string ModelName,
    Guid? ApiKeyId,
    string? Endpoint,
    string SystemPrompt);
