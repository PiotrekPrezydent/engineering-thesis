using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Identity.Integration;

namespace Dara.Server.Modules.Plugins.Application.Cascades.CreateClientPluginRegistry;

// one handler of an event per module: the client gets a registry owned by its account
public class UserClientRegisteredIntegrationEventHandler : IIntegrationEventHandler<UserClientRegisteredIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public UserClientRegisteredIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(UserClientRegisteredIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new CreateClientPluginRegistryCommand(integrationEvent.ClientId, integrationEvent.UserId));
    }
}
