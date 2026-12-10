using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.Subscribers.InternalCommands.RemoveSubscriber;

public class RemoveSubscriberCommandHandler : ICommandHandler<RemoveSubscriberCommand>
{
    private readonly IPluginSubscriberRepository _subscribers;
    private readonly IPluginInstallationRepository _installations;

    public RemoveSubscriberCommandHandler(IPluginSubscriberRepository subscribers, IPluginInstallationRepository installations)
    {
        _subscribers = subscribers;
        _installations = installations;
    }

    // the few installations of one client go with it in one save, so none is left without its subscriber
    public async Task HandleAsync(RemoveSubscriberCommand command)
    {
        var subscriber = await _subscribers.FindByIdAsync(new ClientId(command.ClientId));
        if (subscriber is null)
        {
            return;
        }

        foreach (var installation in await _installations.GetBySubscriberAsync(subscriber.Id))
        {
            installation.Remove();
            _installations.Remove(installation);
        }

        _subscribers.Remove(subscriber);
    }
}
