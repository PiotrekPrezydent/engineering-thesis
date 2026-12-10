using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.Modules.Identity.Application.AccessControl;

// the access schema of the module says which relations give them
public static class IdentityPermissions
{
    public static readonly Permission GetUser = new("get_user");
    public static readonly Permission ManageUser = new("manage_user");
    public static readonly Permission ChangeUserEmail = new("change_user_email");
    public static readonly Permission ChangeUserPassword = new("change_user_password");
    public static readonly Permission CreateClientRegistrationCode = new("create_client_registration_code");
    public static readonly Permission GrantUserManager = new("grant_user_manager");

    public static readonly Permission ActAsClient = new("act_as_client");
    public static readonly Permission GetClient = new("get_client");
    public static readonly Permission RenameClient = new("rename_client");
    public static readonly Permission RevokeClient = new("revoke_client");
    public static readonly Permission CreateClientLoginCode = new("create_client_login_code");
}
