using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// everything the model needs: the snapshots of the run (the members with their tools) and the key read right before the call, null
// for a configuration without a key; the system prompt of the configuration goes after the fixed prompt
public record PlanGenerationRequest(
    string PromptText,
    string AuthorName,
    AgentConfigurationSnapshot Configuration,
    string? ApiKey,
    GroupSnapshot Group);
