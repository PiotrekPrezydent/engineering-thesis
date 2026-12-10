using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.Plugins;

public interface IPluginRepository : IRepository
{
    Task AddAsync(Plugin plugin);

    Task<Plugin> GetByIdAsync(PluginId id);

    // removed plugins too, the name rule skips them
    Task<IReadOnlyList<Plugin>> GetByOwnerOnServerAsync(FileStorageServerId serverId, UserId ownerId);

    // plugins of every owner that were not removed
    Task<int> CountLiveOnServerAsync(FileStorageServerId serverId);
}
