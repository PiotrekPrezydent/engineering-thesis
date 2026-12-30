using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Groups.Application.Members.InternalCommands.MarkMemberRevoked;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Groups.Application.Members.IntegrationEvents;

internal class ClientRevokedIntegrationEventHandler : IIntegrationEventHandler<ClientRevokedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClientRevokedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ClientRevokedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new MarkMemberRevokedCommand(integrationEvent.ClientId, integrationEvent.MainClientId));
    }
}
