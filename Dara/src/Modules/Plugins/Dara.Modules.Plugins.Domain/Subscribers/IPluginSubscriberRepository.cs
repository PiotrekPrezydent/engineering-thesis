using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.Subscribers;

public interface IPluginSubscriberRepository : IRepository
{
    Task AddAsync(PluginSubscriber subscriber);

    // of an existing installation
    Task<PluginSubscriber> GetByIdAsync(ClientId id);

    // null for a client that did not come from identity yet
    Task<PluginSubscriber?> FindByIdAsync(ClientId id);
}
