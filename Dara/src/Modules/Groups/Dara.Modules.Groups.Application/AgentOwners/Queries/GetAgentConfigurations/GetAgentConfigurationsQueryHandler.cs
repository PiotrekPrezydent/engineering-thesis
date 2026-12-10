using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentConfigurations;

public class GetAgentConfigurationsQueryHandler : IQueryHandler<GetAgentConfigurationsQuery, List<AgentConfigurationDto>>
{
    private readonly IReadModel _readModel;

    public GetAgentConfigurationsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<AgentConfigurationDto>> HandleAsync(GetAgentConfigurationsQuery query)
    {
        var userId = new UserId(query.UserId);
        var owner = await _readModel.Query<AgentOwner>()
            .Include(o => o.Configurations)
            .SingleOrDefaultAsync(o => o.Id == userId);

        return (owner?.Configurations ?? [])
            .OrderBy(c => c.Name)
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
