using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations;

public interface IPluginInstallationRepository : IRepository
{
    Task AddAsync(PluginInstallation installation);

    Task<PluginInstallation> GetByIdAsync(PluginInstallationId id);

    Task<PluginInstallation?> FindByIdAsync(PluginInstallationId id);

    Task<PluginInstallation?> GetByClientAndPluginAsync(ClientId clientId, PluginId pluginId);

    Task<IReadOnlyList<PluginInstallation>> GetByClientAsync(ClientId clientId);

    // every client with the plugin, for auto update and a changed description
    Task<IReadOnlyList<PluginInstallation>> GetByPluginAsync(PluginId pluginId);

    // after the registry removed it, in the same save
    void Remove(PluginInstallation installation);
}
