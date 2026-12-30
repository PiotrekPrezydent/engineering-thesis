using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.FileStorageServers;

internal class FileStorageServerRepository : IFileStorageServerRepository
{
    private readonly PluginsContext _context;

    public FileStorageServerRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(FileStorageServer server)
    {
        await _context.FileStorageServers.AddAsync(server);
    }

    public async Task<FileStorageServer> GetByIdAsync(FileStorageServerId id)
    {
        return await _context.FileStorageServers.FindAsync(id)
            ?? throw new EntityNotFoundException("FileStorageServer", id);
    }

    public async Task<FileStorageServer> GetDefaultAsync()
    {
        return await _context.FileStorageServers.FirstOrDefaultAsync(s => s.IsDefault)
            ?? throw new InvalidOperationException("No default file storage server, Dara.MigrationService inserts it");
    }
}
