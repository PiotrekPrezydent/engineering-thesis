using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.Plugins;

public interface IPluginRepository : IRepository
{
    Task AddAsync(Plugin plugin);

    Task<Plugin> GetByIdAsync(PluginId id);

    // removed plugins too, the collection rule skips them
    Task<IReadOnlyList<Plugin>> GetByCollectionAsync(PluginCollectionId collectionId);
}
