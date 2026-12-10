using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;

// no next cursor on the last page
public record AgentRunsPage(List<AgentRunSummaryDto> Items, string? NextCursor);
