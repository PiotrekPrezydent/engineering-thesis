using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Groups.Application.Members.IntegrationEvents;

// every client becomes a member, the main client of an account too
internal class ClientRegisteredIntegrationEventHandler : IIntegrationEventHandler<ClientRegisteredIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClientRegisteredIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ClientRegisteredIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new CreateMemberCommand(
            integrationEvent.ClientId,
            integrationEvent.UserId,
            integrationEvent.Kind,
            integrationEvent.Name));
    }
}
