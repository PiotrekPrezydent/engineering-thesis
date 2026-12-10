using Dara.BuildingBlocks.Infrastructure.AccessControl;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsPermissions;
using static Dara.Modules.Plugins.Infrastructure.AccessControl.PluginsRelations;
using Resources = Dara.Modules.Plugins.Infrastructure.AccessControl.PluginsResources;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

// the panel changes an installation acting as its client
internal static class PluginInstallationAccess
{
    public static ResourceDefinition Definition => new(Resources.PluginInstallation)
    {
        Relations =
        {
            [Subscriber] = Resources.Subscriber
        },
        Permissions =
        {
            [GetPluginInstallation] = Subscriber,
            [ChangePluginInstallation] = Subscriber,
            [RemovePluginInstallation] = Subscriber
        }
    };
}
