using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Subscribers;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;

internal class GetPluginsQueryHandler : IQueryHandler<GetPluginsQuery, List<PluginSummaryDto>>
{
    private readonly IReadModel _readModel;

    public GetPluginsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<PluginSummaryDto>> HandleAsync(GetPluginsQuery query)
    {
        HashSet<PluginId>? installed = null;
        if (query.InstallableForClientId is { } clientId)
        {
            installed = await FindInstalledAsync(new ClientId(clientId));
            if (installed is null)
            {
                return [];
            }
        }

        var ids = query.Ids.Select(id => new PluginId(id)).ToList();
        var plugins = _readModel.Query<Plugin>().Where(p => ids.Contains(p.Id) && !p.IsRemoved);
        if (query.ServerId is { } id)
        {
            var serverId = new FileStorageServerId(id);
            plugins = plugins.Where(p => p.ServerId == serverId);
        }

        // only the date of the current release, the signatures of every release would be read for nothing
        var rows = await (
            from plugin in plugins
            join server in _readModel.Query<FileStorageServer>() on plugin.ServerId equals server.Id
            join release in _readModel.Query<PluginRelease>() on plugin.CurrentReleaseId equals release.Id
            orderby server.Name, plugin.Name
            select new { Plugin = plugin, ServerName = server.Name, release.UploadedAt }).ToListAsync();

        return rows
            .Select(r => new PluginSummaryDto(
                r.Plugin.Id.Value,
                r.Plugin.ServerId.Value,
                r.ServerName,
                r.Plugin.OwnerId.Value,
                r.Plugin.Name,
                r.Plugin.Description,
                r.Plugin.CurrentReleaseId.Value,
                r.UploadedAt,
                installed?.Contains(r.Plugin.Id)))
            .ToList();
    }

    // null for a client that cannot have plugins or was revoked
    private async Task<HashSet<PluginId>?> FindInstalledAsync(ClientId clientId)
    {
        if (!await _readModel.Query<PluginSubscriber>().AnyAsync(s => s.Id == clientId && s.HostsPlugins && !s.IsRevoked))
        {
            return null;
        }

        var pluginIds = await _readModel.Query<PluginInstallation>()
            .Where(i => i.SubscriberId == clientId)
            .Select(i => i.PluginId)
            .ToListAsync();
        return pluginIds.ToHashSet();
    }
}
