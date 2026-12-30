using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.StorageServerScans;

internal class StorageServerScanRepository : IStorageServerScanRepository
{
    private readonly PluginsContext _context;

    public StorageServerScanRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(StorageServerScan scan)
    {
        await _context.StorageServerScans.AddAsync(scan);
    }

    public async Task<StorageServerScan?> FindAsync(FileStorageServerId serverId)
    {
        return await _context.StorageServerScans.Include(s => s.RefusedFiles).SingleOrDefaultAsync(s => s.ServerId == serverId);
    }
}
