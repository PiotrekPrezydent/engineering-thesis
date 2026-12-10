using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.Modules.Plugins.Application.AccessControl;

// the access schema of the module says which relations give them
public static class PluginsPermissions
{
    public static readonly Permission GetStorageServer = new("get_storage_server");
    public static readonly Permission StorePlugin = new("store_plugin");
    public static readonly Permission ChangeStorageServer = new("change_storage_server");
    public static readonly Permission RemoveStorageServer = new("remove_storage_server");
    public static readonly Permission GrantStorageServerReader = new("grant_storage_server_reader");

    public static readonly Permission GetPlugin = new("get_plugin");
    public static readonly Permission InstallPlugin = new("install_plugin");
    public static readonly Permission ChangePlugin = new("change_plugin");
    public static readonly Permission ChangePluginDocumentation = new("change_plugin_documentation");
    public static readonly Permission PublishPluginRelease = new("publish_plugin_release");
    public static readonly Permission RemovePlugin = new("remove_plugin");
    public static readonly Permission GrantPluginReader = new("grant_plugin_reader");

    public static readonly Permission GetPluginInstallation = new("get_plugin_installation");
    public static readonly Permission ChangePluginInstallation = new("change_plugin_installation");
    public static readonly Permission RemovePluginInstallation = new("remove_plugin_installation");
}
