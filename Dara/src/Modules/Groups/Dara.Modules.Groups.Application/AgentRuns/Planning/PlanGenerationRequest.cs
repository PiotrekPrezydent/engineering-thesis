using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Planning;

// the snapshots of the run and the key read right before the call, null for a configuration without a key; the prompt has the
// time it was sent, in the time zone of the server, because the server does not know the one of the author
public record PlanGenerationRequest(
    AgentRunId AgentRunId,
    string PromptText,
    DateTimeOffset SentAt,
    string AuthorName,
    AgentConfigurationSnapshot Configuration,
    string? ApiKey,
    GroupSnapshot Group);
