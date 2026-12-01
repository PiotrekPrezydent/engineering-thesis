using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Infrastructure.CollectionSubscribers;

public class CollectionSubscriberRepository : ICollectionSubscriberRepository
{
    private readonly PluginsContext _context;

    public CollectionSubscriberRepository(PluginsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(CollectionSubscriber subscriber)
    {
        await _context.CollectionSubscribers.AddAsync(subscriber);
    }

    public async Task<CollectionSubscriber> GetByIdAsync(UserId id)
    {
        return await FindByIdAsync(id) ?? throw new EntityNotFoundException("CollectionSubscriber", id);
    }

    public async Task<CollectionSubscriber?> FindByIdAsync(UserId id)
    {
        return await _context.CollectionSubscribers.FirstOrDefaultAsync(s => s.Id == id);
    }
}
