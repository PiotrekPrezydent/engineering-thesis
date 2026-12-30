using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.Subscribers.InternalCommands.RevokeSubscriber;

namespace Dara.Modules.Plugins.Application.Subscribers.Events;

// the revoked client gets no more plugins and every installation of it goes
public class ClientRevokedIntegrationEventHandler : IIntegrationEventHandler<ClientRevokedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClientRevokedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ClientRevokedIntegrationEvent integrationEvent)
    {
        if (integrationEvent.Kind == ClientKinds.PluginHost)
        {
            await _commandScheduler.EnqueueAsync(new RevokeSubscriberCommand(integrationEvent.ClientId, integrationEvent.UserId));
        }
    }
}
