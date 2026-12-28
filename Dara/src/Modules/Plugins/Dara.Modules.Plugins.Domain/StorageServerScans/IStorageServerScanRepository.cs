using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.StorageServerScans;

public interface IStorageServerScanRepository : IRepository
{
    Task AddAsync(StorageServerScan scan);

    // null when there is no result of a scan yet
    Task<StorageServerScan?> FindAsync(FileStorageServerId serverId);
}
