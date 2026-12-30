using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServerScan;

internal class GetStorageServerScanQueryHandler : IQueryHandler<GetStorageServerScanQuery, StorageServerScanDto?>
{
    private readonly IReadModel _readModel;

    public GetStorageServerScanQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<StorageServerScanDto?> HandleAsync(GetStorageServerScanQuery query)
    {
        var serverId = new FileStorageServerId(query.ServerId);
        if (!await _readModel.Query<FileStorageServer>().AnyAsync(s => s.Id == serverId && !s.IsRemoved))
        {
            return null;
        }

        var scan = await _readModel.Query<StorageServerScan>().Include(s => s.RefusedFiles).SingleOrDefaultAsync(s => s.ServerId == serverId);
        if (scan is null)
        {
            return new StorageServerScanDto(null, null, 0, 0, 0, null, []);
        }

        return new StorageServerScanDto(
            scan.StartedAt,
            scan.EndedAt,
            scan.AddedPluginCount,
            scan.UpdatedPluginCount,
            scan.WaitingFileCount,
            scan.FailureReason,
            scan.RefusedFiles.OrderBy(f => f.FileKey, StringComparer.OrdinalIgnoreCase).Select(f => new RefusedFileDto(f.FileKey, f.Reason)).ToList());
    }
}
