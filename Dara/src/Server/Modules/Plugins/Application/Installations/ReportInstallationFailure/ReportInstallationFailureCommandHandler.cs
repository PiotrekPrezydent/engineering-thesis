using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.ReportInstallationFailure;

public class ReportInstallationFailureCommandHandler : ICommandHandler<ReportInstallationFailureCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public ReportInstallationFailureCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(ReportInstallationFailureCommand command)
    {
        var installationId = new PluginInstallationId(command.InstallationId);
        var installation = await _installations.GetByIdAsync(installationId);

        // an installation of another client looks like a missing one
        if (installation.ClientId != new ClientId(command.ClientId))
        {
            throw new EntityNotFoundException("PluginInstallation", installationId);
        }

        installation.ReportFailure(new PluginReleaseId(command.ReleaseId), command.Reason);
    }
}
