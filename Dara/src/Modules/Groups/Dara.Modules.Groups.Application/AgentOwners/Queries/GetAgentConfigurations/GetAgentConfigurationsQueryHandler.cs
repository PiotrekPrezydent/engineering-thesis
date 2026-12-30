using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentConfigurations;

internal class GetAgentConfigurationsQueryHandler : IQueryHandler<GetAgentConfigurationsQuery, List<AgentConfigurationDto>>
{
    private readonly IReadModel _readModel;

    public GetAgentConfigurationsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<AgentConfigurationDto>> HandleAsync(GetAgentConfigurationsQuery query)
    {
        var userId = new UserId(query.UserId);
        var configurations = await _readModel.Query<AgentOwner>()
            .Where(o => o.Id == userId)
            .SelectMany(o => o.Configurations)
            .OrderBy(c => c.Name)
            .ToListAsync();

        return configurations
            .Select(c => new AgentConfigurationDto(
                c.Id.Value,
                c.Name,
                c.ProviderName,
                c.ModelName,
                c.ApiKeyId?.Value,
                c.Endpoint?.ToString(),
                c.SystemPrompt))
            .ToList();
    }
}
