using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Identity.Application.AccessControl;

// the names of the module in the relation graph; IdentityCompositionRoot says which relations give the permissions
public static class IdentityAuth
{
    public static readonly ResourceType User = new("user");
    public static readonly ResourceType Client = new("client");

    public static class Relations
    {
        // clients of an account
        public static readonly RelationName MainPanel = new("main_panel");
        public static readonly RelationName AuthorizedClient = new("authorized_client");

        // the account of a client that is not the main one: nobody acts for the main client
        public static readonly RelationName ControlledBy = new("controlled_by");
    }

    public static class Permissions
    {
        public static readonly PermissionName GetUser = new("get_user");
        public static readonly PermissionName ManageUser = new("manage_user");
        public static readonly PermissionName ChangeUserEmail = new("change_user_email");
        public static readonly PermissionName ChangeUserPassword = new("change_user_password");
        public static readonly PermissionName CreateClientRegistrationCode = new("create_client_registration_code");

        public static readonly PermissionName GetClient = new("get_client");
        public static readonly PermissionName ActAsClient = new("act_as_client");
        public static readonly PermissionName RenameClient = new("rename_client");
        public static readonly PermissionName RevokeClient = new("revoke_client");
        public static readonly PermissionName CreateClientLoginCode = new("create_client_login_code");
    }
}
