namespace Dara.Contracts.Groups.Responses;

// the chosen configuration, every field is null in a group without an agent
public record GroupAgentResponse(Guid? AgentConfigurationId, string? Name, string? ProviderName, string? ModelName);
