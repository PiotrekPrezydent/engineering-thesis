using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Application.Collections.UnsubscribeCollection;

public class UnsubscribeCollectionCommandHandler : ICommandHandler<UnsubscribeCollectionCommand>
{
    private readonly ICollectionSubscriberRepository _subscribers;

    public UnsubscribeCollectionCommandHandler(ICollectionSubscriberRepository subscribers)
    {
        _subscribers = subscribers;
    }

    public async Task HandleAsync(UnsubscribeCollectionCommand command)
    {
        var subscriber = await _subscribers.GetByIdAsync(new UserId(command.UserId));
        subscriber.Unsubscribe(new PluginCollectionId(command.CollectionId));
    }
}
