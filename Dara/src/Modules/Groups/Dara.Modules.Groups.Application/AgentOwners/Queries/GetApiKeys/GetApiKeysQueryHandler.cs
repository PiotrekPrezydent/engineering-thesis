using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetApiKeys;

internal class GetApiKeysQueryHandler : IQueryHandler<GetApiKeysQuery, List<ApiKeyDto>>
{
    private readonly IReadModel _readModel;

    public GetApiKeysQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<ApiKeyDto>> HandleAsync(GetApiKeysQuery query)
    {
        var userId = new UserId(query.UserId);

        // the encrypted key stays in the database
        return await _readModel.Query<AgentOwner>()
            .Where(o => o.Id == userId)
            .SelectMany(o => o.ApiKeys)
            .OrderBy(k => k.Name)
            .Select(k => new ApiKeyDto(k.Id.Value, k.Name, k.ProviderName))
            .ToListAsync();
    }
}
