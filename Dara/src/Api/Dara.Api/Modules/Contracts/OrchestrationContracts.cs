namespace Dara.Api.Modules.Contracts;

// requests of the orchestration endpoints

public sealed record ListAgentRunsRequest(Guid? GroupId);

public sealed record GetAgentRunRequest(Guid AgentRunId);
