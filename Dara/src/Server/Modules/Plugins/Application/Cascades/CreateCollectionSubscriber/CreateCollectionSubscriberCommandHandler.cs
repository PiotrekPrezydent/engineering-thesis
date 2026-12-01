using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Application.Cascades.CreateCollectionSubscriber;

public class CreateCollectionSubscriberCommandHandler : ICommandHandler<CreateCollectionSubscriberCommand>
{
    private readonly ICollectionSubscriberRepository _subscribers;
    private readonly IPluginCollectionRepository _collections;

    public CreateCollectionSubscriberCommandHandler(ICollectionSubscriberRepository subscribers, IPluginCollectionRepository collections)
    {
        _subscribers = subscribers;
        _collections = collections;
    }

    public async Task HandleAsync(CreateCollectionSubscriberCommand command)
    {
        var userId = new UserId(command.UserId);

        // the creator of a collection may have got the subscriber already
        if (await _subscribers.FindByIdAsync(userId) is not null)
        {
            return;
        }

        var defaults = await _collections.GetDefaultAsync();
        await _subscribers.AddAsync(CollectionSubscriber.Create(userId, defaults.Select(c => c.Id).ToList()));
    }
}
