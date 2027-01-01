using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;

// get_agent_run guards the reading (the author, a participant, the owner of the group); the reader only marks the devices of
// its account; null for a run that does not exist
public record GetAgentRunQuery(Guid AgentRunId, Guid ReaderId) : IQuery<AgentRunDto?>;
