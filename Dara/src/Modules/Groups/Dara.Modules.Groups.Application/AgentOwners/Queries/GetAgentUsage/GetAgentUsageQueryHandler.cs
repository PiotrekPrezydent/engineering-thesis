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
        var usage = await _readModel.Query<AgentRun>()
            .Where(r => r.Configuration.AgentOwnerId == userId)
            .GroupBy(r => new
            {
                r.Configuration.ConfigurationId,
                r.Configuration.ApiKeyId,
                r.Configuration.ProviderName,
                r.Configuration.ModelName
            })
            .Select(g => new
            {
                g.Key,
                Runs = g.Count(),
                InputTokens = g.Sum(r => r.TokenUsage.InputTokens),
                OutputTokens = g.Sum(r => r.TokenUsage.OutputTokens)
            })
            .ToListAsync();

        return usage
            .Select(u => new AgentUsageDto(u.Key.ConfigurationId.Value, u.Key.ApiKeyId?.Value, u.Key.ProviderName, u.Key.ModelName, u.Runs,
                u.InputTokens, u.OutputTokens))
            .OrderBy(u => u.ProviderName)
            .ThenBy(u => u.ModelName)
            .ToList();
    }
}
