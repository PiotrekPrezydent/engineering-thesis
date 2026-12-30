using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.Plugins;

public interface IPluginRepository : IRepository
{
    Task AddAsync(Plugin plugin);

    // the changes of the plugin are not saved
    void Discard(Plugin plugin);

    Task<Plugin> GetByIdAsync(PluginId id);

    // removed plugins too, the name rule skips them
    Task<IReadOnlyList<Plugin>> GetByOwnerOnServerAsync(FileStorageServerId serverId, UserId ownerId);

    // also a release of a removed plugin, whose files have a cleaning of their own
    Task<bool> HasReleaseFileAsync(FileStorageServerId serverId, string fileKey);

    // plugins of every owner that were not removed
    Task<int> CountLiveOnServerAsync(FileStorageServerId serverId);
}
