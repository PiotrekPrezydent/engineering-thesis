using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.PluginInstallations;

internal class PluginInstallationRepository : IPluginInstallationRepository
{
    private readonly PluginsContext _context;

    public PluginInstallationRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(PluginInstallation installation)
    {
        await _context.PluginInstallations.AddAsync(installation);
    }

    public async Task<PluginInstallation> GetByIdAsync(PluginInstallationId id)
    {
        return await FindByIdAsync(id) ?? throw new EntityNotFoundException("PluginInstallation", id);
    }

    public async Task<PluginInstallation?> FindByIdAsync(PluginInstallationId id)
    {
        return await _context.PluginInstallations.FirstOrDefaultAsync(i => i.Id == id);
    }

    public async Task<bool> ExistsAsync(ClientId subscriberId, PluginId pluginId)
    {
        return await _context.PluginInstallations.AnyAsync(i => i.SubscriberId == subscriberId && i.PluginId == pluginId);
    }

    public async Task<IReadOnlyList<PluginInstallation>> GetBySubscriberAsync(ClientId subscriberId)
    {
        return await _context.PluginInstallations.Where(i => i.SubscriberId == subscriberId).ToListAsync();
    }

    public async Task<IReadOnlyList<PluginInstallation>> GetByPluginAsync(PluginId pluginId)
    {
        return await _context.PluginInstallations.Where(i => i.PluginId == pluginId).ToListAsync();
    }

    public void Remove(PluginInstallation installation)
    {
        _context.PluginInstallations.Remove(installation);
    }
}
