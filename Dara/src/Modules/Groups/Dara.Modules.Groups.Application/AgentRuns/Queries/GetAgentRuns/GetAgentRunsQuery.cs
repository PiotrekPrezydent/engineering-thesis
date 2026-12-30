using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;

// ids are the runs the caller may read (LookupResources of get_agent_run); the newest first, in one group when GroupId is given,
// the cursor is the next cursor of the page before
public record GetAgentRunsQuery(IReadOnlyCollection<Guid> Ids, Guid? GroupId, string? Cursor, int Limit = 50) : IQuery<AgentRunsPage>;
