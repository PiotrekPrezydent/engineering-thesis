using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Infrastructure.PluginCollections;

public class PluginCollectionRepository : IPluginCollectionRepository
{
    private readonly PluginsContext _context;

    public PluginCollectionRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(PluginCollection collection)
    {
        await _context.PluginCollections.AddAsync(collection);
    }

    public async Task<PluginCollection> GetByIdAsync(PluginCollectionId id)
    {
        return await _context.PluginCollections.FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new EntityNotFoundException("PluginCollection", id);
    }

    public async Task<IReadOnlyList<PluginCollection>> GetDefaultAsync()
    {
        return await _context.PluginCollections.Where(c => c.IsDefault).ToListAsync();
    }
}
