using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.Subscribers.InternalCommands.RevokeSubscriber;

internal class RevokeSubscriberCommandHandler : ICommandHandler<RevokeSubscriberCommand>
{
    private readonly IPluginSubscriberRepository _subscribers;

    public RevokeSubscriberCommandHandler(IPluginSubscriberRepository subscribers)
    {
        _subscribers = subscribers;
    }

    public async Task HandleAsync(RevokeSubscriberCommand command)
    {
        var clientId = new ClientId(command.ClientId);
        var subscriber = await _subscribers.FindByIdAsync(clientId);
        if (subscriber is null)
        {
            // the revocation came before the registration
            subscriber = PluginSubscriber.Register(clientId, new UserId(command.UserId), command.HostsPlugins);
            await _subscribers.AddAsync(subscriber);
        }

        subscriber.Revoke();
    }
}
