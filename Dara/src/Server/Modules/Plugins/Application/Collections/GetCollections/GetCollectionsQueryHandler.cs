using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Collections.GetCollections;

public class GetCollectionsQueryHandler : IQueryHandler<GetCollectionsQuery, IReadOnlyList<CollectionDto>>
{
    private readonly IReadModel _readModel;

    public GetCollectionsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<IReadOnlyList<CollectionDto>> HandleAsync(GetCollectionsQuery query)
    {
        var userId = new UserId(query.UserId);
        var subscriber = await _readModel.Query<CollectionSubscriber>().FirstOrDefaultAsync(s => s.Id == userId);
        var collections = await _readModel.Query<PluginCollection>().ToListAsync();

        // every collection is public until authorization comes
        return collections
            .OrderBy(c => c.Name)
            .Select(c => new CollectionDto(c.Id.Value, c.Name, c.Description, c.IsDefault, c.CreatorId.Value, subscriber?.IsSubscribed(c.Id) ?? false))
            .ToList();
    }
}
