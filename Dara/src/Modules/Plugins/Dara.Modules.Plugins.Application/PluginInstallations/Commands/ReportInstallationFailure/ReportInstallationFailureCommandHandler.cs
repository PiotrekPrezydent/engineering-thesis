using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ReportInstallationFailure;

internal class ReportInstallationFailureCommandHandler : ICommandHandler<ReportInstallationFailureCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public ReportInstallationFailureCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(ReportInstallationFailureCommand command)
    {
        var installation = await _installations.GetOwnedAsync(command.InstallationId, command.ClientId);

        installation.ReportFailure(new PluginReleaseId(command.ReleaseId), command.Reason);
    }
}
