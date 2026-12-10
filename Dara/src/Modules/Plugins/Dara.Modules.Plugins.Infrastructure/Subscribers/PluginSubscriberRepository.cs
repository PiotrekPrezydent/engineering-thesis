using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Subscribers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.Subscribers;

public class PluginSubscriberRepository : IPluginSubscriberRepository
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

    public async Task<PluginSubscriber?> FindByIdAsync(ClientId id)
    {
        return await _context.PluginSubscribers.FirstOrDefaultAsync(s => s.Id == id);
    }

    public void Remove(PluginSubscriber subscriber)
    {
        _context.PluginSubscribers.Remove(subscriber);
    }
}
