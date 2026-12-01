using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetCollectionPlugins;

public class GetCollectionPluginsQueryHandler : IQueryHandler<GetCollectionPluginsQuery, IReadOnlyList<PluginSummaryDto>>
{
    private readonly IReadModel _readModel;

    public GetCollectionPluginsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<IReadOnlyList<PluginSummaryDto>> HandleAsync(GetCollectionPluginsQuery query)
    {
        var collectionId = new PluginCollectionId(query.CollectionId);
        var plugins = await _readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .Where(p => p.CollectionId == collectionId && !p.IsRemoved)
            .ToListAsync();

        return plugins
            .OrderBy(p => p.Name)
            .Select(p => new PluginSummaryDto(p.Id.Value, p.Name, p.Description, p.CurrentRelease.Version, p.AllowsAutoUpdate))
            .ToList();
    }
}
