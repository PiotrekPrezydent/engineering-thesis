using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations;

public interface IPluginInstallationRepository : IRepository
{
    Task AddAsync(PluginInstallation installation);

    Task<PluginInstallation> GetByIdAsync(PluginInstallationId id);

    Task<PluginInstallation?> FindByIdAsync(PluginInstallationId id);

    Task<bool> ExistsAsync(ClientId subscriberId, PluginId pluginId);

    Task<IReadOnlyList<PluginInstallation>> GetBySubscriberAsync(ClientId subscriberId);

    // of every subscriber, for a new release, a changed documentation and a removed plugin
    Task<IReadOnlyList<PluginInstallation>> GetByPluginAsync(PluginId pluginId);

    // after PluginInstallation.Remove, in the same save
    void Remove(PluginInstallation installation);
}
