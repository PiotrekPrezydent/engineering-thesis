using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Resources = Dara.Modules.Plugins.Infrastructure.AccessControl.PluginsResources;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

internal static class SubscriberAccess
{
    public static ResourceDefinition Definition => new(Resources.Subscriber);
}
