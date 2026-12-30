namespace Dara.Modules.Plugins.Domain.FileStorageServers;

public interface IFileStorageServerRepository : IRepository
{
    Task AddAsync(FileStorageServer server);

    Task<FileStorageServer> GetByIdAsync(FileStorageServerId id);

    // where plugins added without a server go; Dara.MigrationService inserts it
    Task<FileStorageServer> GetDefaultAsync();
}
