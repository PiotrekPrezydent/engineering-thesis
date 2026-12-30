using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServer;

internal class GetStorageServerQueryHandler : IQueryHandler<GetStorageServerQuery, StorageServerDto?>
{
    private readonly IReadModel _readModel;

    public GetStorageServerQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<StorageServerDto?> HandleAsync(GetStorageServerQuery query)
    {
        var serverId = new FileStorageServerId(query.ServerId);
        return await _readModel.Query<FileStorageServer>()
            .Where(s => s.Id == serverId && !s.IsRemoved)
            .ToDtos(_readModel.Query<Plugin>())
            .SingleOrDefaultAsync();
    }
}
