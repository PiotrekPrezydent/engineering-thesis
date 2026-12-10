using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetApiKeys;

public class GetApiKeysQueryHandler : IQueryHandler<GetApiKeysQuery, List<ApiKeyDto>>
{
    private readonly IReadModel _readModel;

    public GetApiKeysQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<ApiKeyDto>> HandleAsync(GetApiKeysQuery query)
    {
        var userId = new UserId(query.UserId);
        var owner = await _readModel.Query<AgentOwner>()
            .Include(o => o.ApiKeys)
            .SingleOrDefaultAsync(o => o.Id == userId);

        // never the encrypted key either
        return (owner?.ApiKeys ?? [])
            .OrderBy(k => k.Name)
            .Select(k => new ApiKeyDto(k.Id.Value, k.Name, k.ProviderName))
            .ToList();
    }
}
