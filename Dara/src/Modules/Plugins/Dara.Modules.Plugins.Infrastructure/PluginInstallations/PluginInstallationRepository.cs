using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.PluginInstallations;

public class PluginInstallationRepository : IPluginInstallationRepository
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
        return await Installations().FirstOrDefaultAsync(i => i.Id == id);
    }

    public async Task<PluginInstallation?> GetByClientAndPluginAsync(ClientId clientId, PluginId pluginId)
    {
        return await Installations().FirstOrDefaultAsync(i => i.ClientId == clientId && i.PluginId == pluginId);
    }

    public async Task<IReadOnlyList<PluginInstallation>> GetByClientAsync(ClientId clientId)
    {
        return await Installations().Where(i => i.ClientId == clientId).ToListAsync();
    }

    public async Task<IReadOnlyList<PluginInstallation>> GetByPluginAsync(PluginId pluginId)
    {
        return await Installations().Where(i => i.PluginId == pluginId).ToListAsync();
    }

    public void Remove(PluginInstallation installation)
    {
        _context.PluginInstallations.Remove(installation);
    }

    private IQueryable<PluginInstallation> Installations()
    {
        return _context.PluginInstallations.Include(i => i.Functions);
    }
}
