using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the snapshots of the run and the key read right before the call, null for a configuration without a key
public record PlanGenerationRequest(
    string PromptText,
    string AuthorName,
    AgentConfigurationSnapshot Configuration,
    string? ApiKey,
    GroupSnapshot Group);
