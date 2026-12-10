using Dara.BuildingBlocks.Infrastructure.AccessControl;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsPermissions;
using static Dara.Modules.Plugins.Infrastructure.AccessControl.IdentityNames;
using static Dara.Modules.Plugins.Infrastructure.AccessControl.PluginsRelations;
using Resources = Dara.Modules.Plugins.Infrastructure.AccessControl.PluginsResources;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

internal static class StorageServerAccess
{
    public static ResourceDefinition Definition => new(Resources.StorageServer)
    {
        Relations =
        {
            [Owner] = User,
            [Reader] = User
        },
        Permissions =
        {
            [GetStorageServer] = Owner.To(GetUser) | Reader.To(GetUser),
            [StorePlugin] = Owner.To(ManageUser),
            [ChangeStorageServer] = Owner.To(ManageUser),
            [RemoveStorageServer] = Owner.To(ManageUser),
            [GrantStorageServerReader] = Owner.To(ManageUser)
        }
    };
}
