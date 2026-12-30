namespace Dara.Modules.Groups.Application.Groups.Queries.Dtos;

// every field but the group is null for a group without an agent
public record GroupAgentDto(Guid GroupId, Guid? AgentConfigurationId, string? Name, string? ProviderName, string? ModelName);
