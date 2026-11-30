using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Infrastructure.Plugins;

public class PluginRepository : IPluginRepository
{
    private readonly PluginsContext _context;

    public PluginRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Plugin plugin)
    {
        await _context.Plugins.AddAsync(plugin);
    }

    public async Task<Plugin> GetByIdAsync(PluginId id)
    {
        return await Plugins().FirstOrDefaultAsync(p => p.Id == id) ?? throw new EntityNotFoundException("Plugin", id);
    }

    public async Task<IReadOnlyList<Plugin>> GetByCollectionAsync(PluginCollectionId collectionId)
    {
        return await Plugins().Where(p => p.CollectionId == collectionId).ToListAsync();
    }

    private IQueryable<Plugin> Plugins()
    {
        return _context.Plugins.Include(p => p.Releases).Include(p => p.Variables);
    }
}
