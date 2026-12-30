using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetOverduePlanGenerations;

// the oldest first and at most one batch, the worker asks again for the rest
internal class GetOverduePlanGenerationsQueryHandler : IQueryHandler<GetOverduePlanGenerationsQuery, List<OverduePlanGenerationDto>>
{
    private const int BatchSize = 100;

    private readonly IReadModel _readModel;

    public GetOverduePlanGenerationsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<OverduePlanGenerationDto>> HandleAsync(GetOverduePlanGenerationsQuery query)
    {
        var ids = await _readModel.Query<AgentRun>()
            .Where(r => r.Status == AgentRunStatus.PlanGenerating && r.StartedAt < query.StartedBefore)
            .OrderBy(r => r.StartedAt)
            .Take(BatchSize)
            .Select(r => r.Id)
            .ToListAsync();

        return ids.Select(id => new OverduePlanGenerationDto(id.Value)).ToList();
    }
}
