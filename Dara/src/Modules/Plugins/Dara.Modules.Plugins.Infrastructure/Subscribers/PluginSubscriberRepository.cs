using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Subscribers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.Subscribers;

internal class PluginSubscriberRepository : IPluginSubscriberRepository
{
    private readonly PluginsContext _context;

    public PluginSubscriberRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(PluginSubscriber subscriber)
    {
        await _context.PluginSubscribers.AddAsync(subscriber);
    }

    public async Task<PluginSubscriber> GetByIdAsync(ClientId id)
    {
        return await FindByIdAsync(id) ?? throw new EntityNotFoundException("PluginSubscriber", id);
    }

    public async Task<PluginSubscriber?> FindByIdAsync(ClientId id)
    {
        return await _context.PluginSubscribers.FirstOrDefaultAsync(s => s.Id == id);
    }
}
