using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Plugins.Application.AccessControl;

// the names of the module in the relation graph; PluginsCompositionRoot says which relations give the permissions
public static class PluginsAuth
{
    public static readonly ResourceType StorageServer = new("storage_server");
    public static readonly ResourceType Plugin = new("plugin");
    public static readonly ResourceType PluginInstallation = new("plugin_installation");

    // a client that may have plugins, only a subject; its id is the id of the client
    public static readonly ResourceType Subscriber = new("subscriber");

    // defined by identity, only the name is repeated here
    public static readonly ResourceType User = new("user");

    public static class Relations
    {
        // the account of a server or a plugin
        public static readonly RelationName Owner = new("owner");
        // an account the owner granted the access to
        public static readonly RelationName Reader = new("reader");

        // the server of a plugin
        public static readonly RelationName Parent = new("parent");

        // the client of an installation
        public static readonly RelationName Subscriber = new("subscriber");
    }

    public static class Permissions
    {
        public static readonly PermissionName GetStorageServer = new("get_storage_server");
        public static readonly PermissionName StorePlugin = new("store_plugin");
        public static readonly PermissionName ChangeStorageServer = new("change_storage_server");
        public static readonly PermissionName RemoveStorageServer = new("remove_storage_server");
        public static readonly PermissionName GrantStorageServerReader = new("grant_storage_server_reader");

        public static readonly PermissionName GetPlugin = new("get_plugin");
        public static readonly PermissionName InstallPlugin = new("install_plugin");
        public static readonly PermissionName ChangePlugin = new("change_plugin");
        public static readonly PermissionName ChangePluginDocumentation = new("change_plugin_documentation");
        public static readonly PermissionName PublishPluginRelease = new("publish_plugin_release");
        public static readonly PermissionName RemovePlugin = new("remove_plugin");
        public static readonly PermissionName GrantPluginReader = new("grant_plugin_reader");

        public static readonly PermissionName GetPluginInstallation = new("get_plugin_installation");
        public static readonly PermissionName ChangePluginInstallation = new("change_plugin_installation");
        public static readonly PermissionName RemovePluginInstallation = new("remove_plugin_installation");

        // defined by identity
        public static readonly PermissionName GetUser = new("get_user");
        public static readonly PermissionName ManageUser = new("manage_user");
    }
}
