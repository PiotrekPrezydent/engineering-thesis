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
        // find sees tracked entities too, also one added in the same unit of work
        return await _context.PluginCollections.FindAsync(id)
            ?? throw new EntityNotFoundException("PluginCollection", id);
    }

    public async Task<IReadOnlyList<PluginCollection>> GetDefaultAsync()
    {
        return await _context.PluginCollections.Where(c => c.IsDefault).ToListAsync();
    }
}
