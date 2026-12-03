using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.FileStorageServers;

public interface IFileStorageServerRepository : IRepository
{
    Task AddAsync(FileStorageServer server);

    Task<FileStorageServer> GetByIdAsync(FileStorageServerId id);

    // where new collections store their releases; Dara.MigrationService inserts it
    Task<FileStorageServer> GetDefaultAsync();
}
