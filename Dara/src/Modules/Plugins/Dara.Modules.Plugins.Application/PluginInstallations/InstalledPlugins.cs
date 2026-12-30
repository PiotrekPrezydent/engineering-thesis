using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.PluginInstallations;

internal static class InstalledPlugins
{
    // with every release and documentation, in separate queries because a single one returns every pair of them
    public static async Task<Dictionary<PluginId, Plugin>> GetPluginsOfAsync(this IReadModel readModel, IReadOnlyCollection<PluginInstallation> installations)
    {
        var pluginIds = installations.Select(i => i.PluginId).Distinct().ToList();
        return await readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .Include(p => p.Documentations)
            .Where(p => pluginIds.Contains(p.Id))
            .AsSplitQuery()
            .ToDictionaryAsync(p => p.Id);
    }
}
