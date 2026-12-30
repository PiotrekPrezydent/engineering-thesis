using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.Subscribers.InternalCommands.AddSubscriber;

internal class AddSubscriberCommandHandler : ICommandHandler<AddSubscriberCommand>
{
    private readonly IPluginSubscriberRepository _subscribers;

    public AddSubscriberCommandHandler(IPluginSubscriberRepository subscribers)
    {
        _subscribers = subscribers;
    }

    public async Task HandleAsync(AddSubscriberCommand command)
    {
        // a repeat and a registration that comes after the revocation change nothing
        var clientId = new ClientId(command.ClientId);
        if (await _subscribers.FindByIdAsync(clientId) is not null)
        {
            return;
        }

        await _subscribers.AddAsync(PluginSubscriber.Register(clientId, new UserId(command.UserId), command.HostsPlugins));
    }
}
