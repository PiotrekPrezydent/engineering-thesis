using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Integration;

namespace Dara.Modules.Orchestration.Application.Participants.ReplaceInstallationTools;

// the client is the participant; the whole state of one installation replaces the tools of that installation only
public class InstalledPluginFunctionsChangedIntegrationEventHandler : IIntegrationEventHandler<InstalledPluginFunctionsChangedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public InstalledPluginFunctionsChangedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(InstalledPluginFunctionsChangedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new ReplaceInstallationToolsCommand(
            integrationEvent.ClientId,
            integrationEvent.PluginInstallationId,
            integrationEvent.Version,
            integrationEvent.Functions));
    }
}
