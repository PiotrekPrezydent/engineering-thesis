using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServers;

internal class GetStorageServersQueryHandler : IQueryHandler<GetStorageServersQuery, List<StorageServerDto>>
{
    private readonly IReadModel _readModel;

    public GetStorageServersQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<StorageServerDto>> HandleAsync(GetStorageServersQuery query)
    {
        var ids = query.Ids.Select(id => new FileStorageServerId(id)).ToList();

        return await _readModel.Query<FileStorageServer>()
            .Where(s => !s.IsRemoved && (s.IsDefault || ids.Contains(s.Id)))
            .OrderBy(s => s.Name)
            .ToDtos(_readModel.Query<Plugin>())
            .ToListAsync();
    }
}
