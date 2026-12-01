namespace Dara.Shared.Contracts.StateSnapshots;

// the endpoint of a local model server or null, the api key only for the group owner
public record GroupAgentSettingsSnapshot(Guid GroupId, Guid OwnerId, string PromptMessagePrefix, string ChatClientProviderName, string ClientModelName,
    string? Endpoint, string? ApiKey);
