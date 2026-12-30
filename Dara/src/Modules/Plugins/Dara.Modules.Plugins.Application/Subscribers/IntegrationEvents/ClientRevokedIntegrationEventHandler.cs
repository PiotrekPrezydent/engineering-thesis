using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.Subscribers.InternalCommands.RevokeSubscriber;

namespace Dara.Modules.Plugins.Application.Subscribers.IntegrationEvents;

// the revoked client gets no more plugins and every installation of it goes
internal class ClientRevokedIntegrationEventHandler : IIntegrationEventHandler<ClientRevokedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClientRevokedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ClientRevokedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new RevokeSubscriberCommand(integrationEvent.ClientId, integrationEvent.UserId,
            integrationEvent.Kind == ClientKinds.PluginHost));
    }
}
