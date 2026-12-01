using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Infrastructure.ClientPluginRegistries;

public class ClientPluginRegistryRepository : IClientPluginRegistryRepository
{
    private readonly PluginsContext _context;

    public ClientPluginRegistryRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(ClientPluginRegistry registry)
    {
        await _context.ClientPluginRegistries.AddAsync(registry);
    }

    public async Task<ClientPluginRegistry> GetByIdAsync(ClientId id)
    {
        return await FindByIdAsync(id) ?? throw new EntityNotFoundException("ClientPluginRegistry", id);
    }

    public async Task<ClientPluginRegistry?> FindByIdAsync(ClientId id)
    {
        return await _context.ClientPluginRegistries.FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<IReadOnlyList<ClientPluginRegistry>> GetByOwnerAsync(UserId ownerId)
    {
        return await _context.ClientPluginRegistries.Where(r => r.OwnerId == ownerId).ToListAsync();
    }

    public async Task<IReadOnlyList<ClientPluginRegistry>> GetWithPluginAsync(PluginId pluginId)
    {
        return await _context.ClientPluginRegistries.Where(r => r.Plugins.Any(p => p.PluginId == pluginId)).ToListAsync();
    }
}
