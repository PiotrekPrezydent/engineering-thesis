using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Application.Collections.SubscribeCollection;

public class SubscribeCollectionCommandHandler : ICommandHandler<SubscribeCollectionCommand>
{
    private readonly ICollectionSubscriberRepository _subscribers;
    private readonly IPluginCollectionRepository _collections;

    public SubscribeCollectionCommandHandler(ICollectionSubscriberRepository subscribers, IPluginCollectionRepository collections)
    {
        _subscribers = subscribers;
        _collections = collections;
    }

    public async Task HandleAsync(SubscribeCollectionCommand command)
    {
        var subscriber = await _subscribers.GetByIdAsync(new UserId(command.UserId));
        var collection = await _collections.GetByIdAsync(new PluginCollectionId(command.CollectionId));
        subscriber.Subscribe(collection);
    }
}
