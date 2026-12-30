using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.Subscribers;

public interface IPluginSubscriberRepository : IRepository
{
    Task AddAsync(PluginSubscriber subscriber);

    // null for a client that cannot have plugins
    Task<PluginSubscriber?> FindByIdAsync(ClientId id);
}
