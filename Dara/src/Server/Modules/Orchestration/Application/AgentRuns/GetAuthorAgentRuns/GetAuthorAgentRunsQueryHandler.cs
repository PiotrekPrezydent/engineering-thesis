using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.GetAuthorAgentRuns;

public class GetAuthorAgentRunsQueryHandler : IQueryHandler<GetAuthorAgentRunsQuery, List<AuthorAgentRunDto>>
{
    private readonly IReadModel _readModel;

    public GetAuthorAgentRunsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<AuthorAgentRunDto>> HandleAsync(GetAuthorAgentRunsQuery query)
    {
        var runs = await _readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .Where(r => r.AuthorId.Match(query.AuthorId) && (query.GroupId == null || r.GroupId.Match(query.GroupId.Value)))
            .ToListAsync();

        return runs
            .OrderByDescending(r => r.StartedAt)
            .Select(r => new AuthorAgentRunDto(r.Id.Value, r.GroupId.Value, r.Prompt, r.Status.Value, r.FailureReason, r.StartedAt, r.EndedAt,
                r.Plan?.Steps.Count ?? 0))
            .ToList();
    }
}
