using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Integration;

namespace Dara.Modules.Plugins.Application.Cascades.CreateClientPluginRegistry;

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
