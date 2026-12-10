using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.Subscribers.InternalCommands.AddSubscriber;

namespace Dara.Modules.Plugins.Application.Subscribers.Events;

// the only place that decides who may have plugins: only a plugin host becomes a subscriber
public class ClientRegisteredIntegrationEventHandler : IIntegrationEventHandler<ClientRegisteredIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClientRegisteredIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ClientRegisteredIntegrationEvent integrationEvent)
    {
        if (integrationEvent.Kind == ClientKinds.PluginHost)
        {
            await _commandScheduler.EnqueueAsync(new AddSubscriberCommand(integrationEvent.ClientId, integrationEvent.UserId));
        }
    }
}
