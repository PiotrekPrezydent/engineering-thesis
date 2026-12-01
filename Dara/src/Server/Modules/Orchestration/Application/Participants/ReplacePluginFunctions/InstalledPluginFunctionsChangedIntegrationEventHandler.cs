using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Integration;

namespace Dara.Server.Modules.Orchestration.Application.Participants.ReplacePluginFunctions;

// minimal adapter: the client is the participant, the installation is the plugin of the participant
public class InstalledPluginFunctionsChangedIntegrationEventHandler : IIntegrationEventHandler<InstalledPluginFunctionsChangedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public InstalledPluginFunctionsChangedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(InstalledPluginFunctionsChangedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new ReplacePluginFunctionsCommand(
            integrationEvent.ClientId,
            integrationEvent.PluginInstallationId,
            integrationEvent.Version,
            integrationEvent.Functions.Select(ToolDtoMapper.ToSnapshot).ToList()));
    }
}
