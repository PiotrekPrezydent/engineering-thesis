using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentUsage;

// by the owner of the key in the configuration a run froze, so leaving a group or removing a configuration loses nothing
internal class GetAgentUsageQueryHandler : IQueryHandler<GetAgentUsageQuery, List<AgentUsageDto>>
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
            .Select(r => new
            {
                r.Configuration.ConfigurationId,
                r.Configuration.ApiKeyId,
                r.Configuration.ProviderName,
                r.Configuration.ModelName,
                r.TokenUsage.InputTokens,
                r.TokenUsage.OutputTokens
            })
            .ToListAsync();

        return runs
            .GroupBy(r => (r.ConfigurationId, r.ApiKeyId, r.ProviderName, r.ModelName))
            .Select(g => new AgentUsageDto(
                g.Key.ConfigurationId.Value,
                g.Key.ApiKeyId?.Value,
                g.Key.ProviderName,
                g.Key.ModelName,
                g.Count(),
                g.Sum(r => r.InputTokens),
                g.Sum(r => r.OutputTokens)))
            .OrderBy(u => u.ProviderName)
            .ThenBy(u => u.ModelName)
            .ToList();
    }
}
