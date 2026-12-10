using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;

// returns the id of the new configuration
public record AddAgentConfigurationCommand(
    Guid UserId,
    string Name,
    string ProviderName,
    string ModelName,
    Guid? ApiKeyId,
    string? Endpoint,
    string SystemPrompt) : ICommand<Guid>;
