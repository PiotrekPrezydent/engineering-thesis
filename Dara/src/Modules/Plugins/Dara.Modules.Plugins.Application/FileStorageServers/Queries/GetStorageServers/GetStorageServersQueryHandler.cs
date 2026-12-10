using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServers;

public class GetStorageServersQueryHandler : IQueryHandler<GetStorageServersQuery, List<StorageServerDto>>
{
    private readonly IReadModel _readModel;

    public GetStorageServersQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<StorageServerDto>> HandleAsync(GetStorageServersQuery query)
    {
        var ids = query.Ids.Select(id => new FileStorageServerId(id)).ToList();

        var servers = await _readModel.Query<FileStorageServer>()
            .Where(s => !s.IsRemoved && (s.IsDefault || ids.Contains(s.Id)))
            .OrderBy(s => s.Name)
            .ToListAsync();

        var serverIds = servers.Select(s => s.Id).ToList();
        var livePluginCounts = await _readModel.Query<Plugin>()
            .Where(p => !p.IsRemoved && serverIds.Contains(p.ServerId))
            .GroupBy(p => p.ServerId)
            .Select(g => new { ServerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.ServerId, g => g.Count);

        return servers.Select(s => s.ToDto(livePluginCounts.GetValueOrDefault(s.Id))).ToList();
    }
}
