using Dara.BuildingBlocks.Infrastructure.AccessControl;
using static Dara.BuildingBlocks.Infrastructure.AccessControl.PermissionExpression;
using static Dara.Modules.Identity.Application.AccessControl.IdentityPermissions;
using static Dara.Modules.Identity.Infrastructure.AccessControl.IdentityRelations;
using Resources = Dara.Modules.Identity.Infrastructure.AccessControl.IdentityResources;

namespace Dara.Modules.Identity.Infrastructure.AccessControl;

internal static class ClientAccess
{
    public static ResourceDefinition Definition => new(Resources.Client)
    {
        Relations =
        {
            [Account] = Resources.User,
            [ControlledBy] = Resources.User
        },
        Permissions =
        {
            [ActAsClient] = Self | ControlledBy.To(ManageUser),
            [GetClient] = Self | Account.To(GetUser),
            [RenameClient] = ActAsClient,
            [RevokeClient] = ActAsClient,
            [CreateClientLoginCode] = ActAsClient
        }
    };
}
