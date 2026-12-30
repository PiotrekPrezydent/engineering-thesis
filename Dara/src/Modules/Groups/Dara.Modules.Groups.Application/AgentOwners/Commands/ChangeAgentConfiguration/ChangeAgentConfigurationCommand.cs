using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeAgentConfiguration;

// the whole configuration, as a put
public record ChangeAgentConfigurationCommand(
    Guid UserId,
    Guid AgentConfigurationId,
    string Name,
    string ProviderName,
    string ModelName,
    Guid? ApiKeyId,
    string? Endpoint,
    string SystemPrompt) : ICommand;
