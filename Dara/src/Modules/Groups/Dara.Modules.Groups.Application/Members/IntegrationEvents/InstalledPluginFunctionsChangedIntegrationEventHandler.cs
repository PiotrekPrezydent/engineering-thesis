using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration;
using Dara.Modules.Groups.Application.Members.InternalCommands.ReplaceMemberTools;
using Dara.Modules.Plugins.Integration.PluginInstallations;

namespace Dara.Modules.Groups.Application.Members.IntegrationEvents;

// the client is the member; the whole state of one installation replaces the tools of that installation only
internal class InstalledPluginFunctionsChangedIntegrationEventHandler : IIntegrationEventHandler<InstalledPluginFunctionsChangedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public InstalledPluginFunctionsChangedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(InstalledPluginFunctionsChangedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new ReplaceMemberToolsCommand(
            integrationEvent.ClientId,
            integrationEvent.PluginInstallationId,
            integrationEvent.SourceSequence,
            integrationEvent.Functions));
    }
}
