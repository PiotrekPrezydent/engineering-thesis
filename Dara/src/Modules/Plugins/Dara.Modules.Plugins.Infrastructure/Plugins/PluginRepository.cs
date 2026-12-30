using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.Plugins;

internal class PluginRepository : IPluginRepository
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

    // the plugin goes first: asking for its entry finds the new release and documentation, so they are let go as well
    public void Discard(Plugin plugin)
    {
        _context.Entry(plugin).State = EntityState.Detached;
        foreach (var part in plugin.Releases.Cast<object>().Concat(plugin.Documentations).ToList())
        {
            _context.Entry(part).State = EntityState.Detached;
        }
    }

    public async Task<Plugin> GetByIdAsync(PluginId id)
    {
        return await Plugins().SingleOrDefaultAsync(p => p.Id == id) ?? throw new EntityNotFoundException("Plugin", id);
    }

    public async Task<IReadOnlyList<Plugin>> GetByOwnerOnServerAsync(FileStorageServerId serverId, UserId ownerId)
    {
        return await Plugins().Where(p => p.ServerId == serverId && p.OwnerId == ownerId).ToListAsync();
    }

    public async Task<bool> HasReleaseFileAsync(FileStorageServerId serverId, string fileKey)
    {
        return await _context.Plugins.AnyAsync(p => p.ServerId == serverId && p.Releases.Any(r => r.FileKey == fileKey));
    }

    public async Task<int> CountLiveOnServerAsync(FileStorageServerId serverId)
    {
        return await _context.Plugins.CountAsync(p => p.ServerId == serverId && !p.IsRemoved);
    }

    // the whole aggregate, in separate queries because a single one returns every pair of a release and a documentation
    private IQueryable<Plugin> Plugins()
    {
        return _context.Plugins.Include(p => p.Releases).Include(p => p.Documentations).AsSplitQuery();
    }
}
