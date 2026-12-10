using Dara.BuildingBlocks.Infrastructure.AccessControl;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsPermissions;
using static Dara.Modules.Plugins.Infrastructure.AccessControl.IdentityNames;
using static Dara.Modules.Plugins.Infrastructure.AccessControl.PluginsRelations;
using Resources = Dara.Modules.Plugins.Infrastructure.AccessControl.PluginsResources;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

// the owner of the server sees and removes the plugins on it, but never publishes code for devices of other accounts
internal static class PluginAccess
{
    public static ResourceDefinition Definition => new(Resources.Plugin)
    {
        Relations =
        {
            [Owner] = User,
            [Parent] = Resources.StorageServer,
            [Reader] = User
        },
        Permissions =
        {
            [GetPlugin] = Owner.To(GetUser) | Reader.To(GetUser) | Parent.To(GetStorageServer),
            [InstallPlugin] = GetPlugin,
            [ChangePlugin] = Owner.To(ManageUser),
            [ChangePluginDocumentation] = Owner.To(ManageUser),
            [PublishPluginRelease] = Owner.To(ManageUser),
            [RemovePlugin] = Owner.To(ManageUser) | Parent.To(ChangeStorageServer),
            [GrantPluginReader] = Owner.To(ManageUser)
        }
    };
}
