using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Common;

namespace Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;

public interface ICollectionSubscriberRepository : IRepository
{
    Task AddAsync(CollectionSubscriber subscriber);

    Task<CollectionSubscriber> GetByIdAsync(UserId id);
}
