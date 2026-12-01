using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Application.Collections.UnsubscribeCollection;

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
