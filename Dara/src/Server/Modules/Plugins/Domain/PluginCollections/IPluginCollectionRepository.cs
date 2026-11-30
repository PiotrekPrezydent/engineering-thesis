using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginCollections;

public interface IPluginCollectionRepository : IRepository
{
    Task AddAsync(PluginCollection collection);

    Task<PluginCollection> GetByIdAsync(PluginCollectionId id);

    // collections of the server, a new account subscribes all of them
    Task<IReadOnlyList<PluginCollection>> GetDefaultAsync();
}
