using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.GetAuthorAgentRuns;

// the runs one client authored, newest first, in one group when GroupId is given
public record GetAuthorAgentRunsQuery(Guid AuthorId, Guid? GroupId) : IQuery<List<AuthorAgentRunDto>>;
