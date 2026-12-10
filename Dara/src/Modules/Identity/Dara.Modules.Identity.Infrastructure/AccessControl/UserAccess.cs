using Dara.BuildingBlocks.Infrastructure.AccessControl;
using static Dara.Modules.Identity.Application.AccessControl.IdentityPermissions;
using static Dara.Modules.Identity.Infrastructure.AccessControl.IdentityRelations;
using Resources = Dara.Modules.Identity.Infrastructure.AccessControl.IdentityResources;

namespace Dara.Modules.Identity.Infrastructure.AccessControl;

internal static class UserAccess
{
    public static ResourceDefinition Definition => new(Resources.User)
    {
        Relations =
        {
            [MainPanel] = Resources.Client,
            [AuthorizedClient] = Resources.Client
        },
        Permissions =
        {
            [GetUser] = MainPanel | AuthorizedClient,
            [ManageUser] = MainPanel,
            [ChangeUserEmail] = ManageUser,
            [ChangeUserPassword] = ManageUser,
            [CreateClientRegistrationCode] = ManageUser
        }
    };
}
