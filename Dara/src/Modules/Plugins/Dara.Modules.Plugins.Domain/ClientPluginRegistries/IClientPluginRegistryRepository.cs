using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.ClientPluginRegistries;

public interface IClientPluginRegistryRepository : IRepository
{
    Task AddAsync(ClientPluginRegistry registry);

    Task<ClientPluginRegistry> GetByIdAsync(ClientId id);

    // null when the client has no registry yet
    Task<ClientPluginRegistry?> FindByIdAsync(ClientId id);

    // clients of one account, for an unsubscribed collection
    Task<IReadOnlyList<ClientPluginRegistry>> GetByOwnerAsync(UserId ownerId);

    // clients that have the plugin, for a plugin removed from its collection
    Task<IReadOnlyList<ClientPluginRegistry>> GetWithPluginAsync(PluginId pluginId);
}
