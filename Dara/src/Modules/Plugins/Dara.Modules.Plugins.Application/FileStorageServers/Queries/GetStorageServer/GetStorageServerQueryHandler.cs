using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServer;

public class GetStorageServerQueryHandler : IQueryHandler<GetStorageServerQuery, StorageServerDto?>
{
    private readonly IReadModel _readModel;

    public GetStorageServerQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<StorageServerDto?> HandleAsync(GetStorageServerQuery query)
    {
        var serverId = new FileStorageServerId(query.ServerId);
        var server = await _readModel.Query<FileStorageServer>().FirstOrDefaultAsync(s => s.Id == serverId && !s.IsRemoved);
        if (server is null)
        {
            return null;
        }

        return server.ToDto(await _readModel.Query<Plugin>().CountAsync(p => p.ServerId == serverId && !p.IsRemoved));
    }
}
