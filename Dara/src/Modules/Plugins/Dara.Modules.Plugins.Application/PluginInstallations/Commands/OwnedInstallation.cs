using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands;

internal static class OwnedInstallation
{
    // the second check after the permission of the route: an installation of another client looks like a missing one
    public static async Task<PluginInstallation> GetOwnedAsync(this IPluginInstallationRepository installations, Guid installationId, Guid clientId)
    {
        var id = new PluginInstallationId(installationId);
        var installation = await installations.GetByIdAsync(id);
        if (installation.SubscriberId != new ClientId(clientId))
        {
            throw new EntityNotFoundException("PluginInstallation", id);
        }

        return installation;
    }
}
