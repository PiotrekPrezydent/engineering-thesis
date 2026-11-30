using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

public interface IPluginRepository : IRepository
{
    Task AddAsync(Plugin plugin);

    Task<Plugin> GetByIdAsync(PluginId id);

    // removed plugins too, the collection rule skips them
    Task<IReadOnlyList<Plugin>> GetByCollectionAsync(PluginCollectionId collectionId);
}
