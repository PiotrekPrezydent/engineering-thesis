using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentUsage;

// by the owner of the key in the configuration a run froze, so leaving a group or removing a configuration loses nothing
public class GetAgentUsageQueryHandler : IQueryHandler<GetAgentUsageQuery, List<AgentUsageDto>>
{
    private readonly IReadModel _readModel;

    public GetAgentUsageQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<AgentUsageDto>> HandleAsync(GetAgentUsageQuery query)
    {
        var userId = new UserId(query.UserId);
        var runs = await _readModel.Query<AgentRun>()
            .Where(r => r.Configuration.AgentOwnerId == userId)
            .Select(r => new { r.Configuration, r.TokenUsage })
            .ToListAsync();

        return runs
            .GroupBy(r => (r.Configuration.ConfigurationId, r.Configuration.ApiKeyId, r.Configuration.ProviderName, r.Configuration.ModelName))
            .Select(g => new AgentUsageDto(
                g.Key.ConfigurationId.Value,
                g.Key.ApiKeyId?.Value,
                g.Key.ProviderName,
                g.Key.ModelName,
                g.Count(),
                g.Sum(r => r.TokenUsage.InputTokens),
                g.Sum(r => r.TokenUsage.OutputTokens)))
            .OrderBy(u => u.ProviderName)
            .ThenBy(u => u.ModelName)
            .ToList();
    }
}
