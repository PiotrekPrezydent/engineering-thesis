using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Groups.Application.Members.InternalCommands.RenameMember;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Groups.Application.Members.IntegrationEvents;

internal class ClientRenamedIntegrationEventHandler : IIntegrationEventHandler<ClientRenamedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClientRenamedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ClientRenamedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new RenameMemberCommand(integrationEvent.ClientId, integrationEvent.SourceSequence, integrationEvent.Name));
    }
}
