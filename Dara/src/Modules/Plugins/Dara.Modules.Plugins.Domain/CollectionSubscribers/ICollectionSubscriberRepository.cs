using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.CollectionSubscribers;

public interface ICollectionSubscriberRepository : IRepository
{
    Task AddAsync(CollectionSubscriber subscriber);

    Task<CollectionSubscriber> GetByIdAsync(UserId id);

    // null when the account has no subscriber yet
    Task<CollectionSubscriber?> FindByIdAsync(UserId id);
}
