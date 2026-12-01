using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetAvailablePlugins;

public class GetAvailablePluginsQueryHandler : IQueryHandler<GetAvailablePluginsQuery, IReadOnlyList<AvailablePluginDto>>
{
    private readonly IReadModel _readModel;

    public GetAvailablePluginsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<IReadOnlyList<AvailablePluginDto>> HandleAsync(GetAvailablePluginsQuery query)
    {
        var clientId = new ClientId(query.ClientId);
        var registry = await _readModel.Query<ClientPluginRegistry>().FirstOrDefaultAsync(r => r.Id == clientId);
        if (registry is null)
        {
            return [];
        }

        var ownerId = registry.OwnerId;
        var subscriber = await _readModel.Query<CollectionSubscriber>().FirstOrDefaultAsync(s => s.Id == ownerId);
        if (subscriber is null)
        {
            return [];
        }

        var collectionIds = subscriber.Subscriptions.Select(s => s.CollectionId).ToList();
        var collections = await _readModel.Query<PluginCollection>().Where(c => collectionIds.Contains(c.Id)).ToListAsync();
        var plugins = await _readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .Where(p => collectionIds.Contains(p.CollectionId) && !p.IsRemoved)
            .ToListAsync();

        var collectionNames = collections.ToDictionary(c => c.Id, c => c.Name);

        return plugins
            .OrderBy(p => collectionNames[p.CollectionId])
            .ThenBy(p => p.Name)
            .Select(p => new AvailablePluginDto(
                p.Id.Value, p.CollectionId.Value, collectionNames[p.CollectionId], p.Name, p.Description, p.CurrentRelease.Version,
                registry.Plugins.Any(r => r.PluginId == p.Id)))
            .ToList();
    }
}
