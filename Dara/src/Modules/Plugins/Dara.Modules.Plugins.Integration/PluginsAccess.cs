using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Plugins.Integration;

// the names of Plugins other modules may use in their access policies
public static class PluginsAccess
{
    public const string PluginInstallation = "plugins.plugin_installation";

    // the client the plugin is installed on
    public static readonly AccessPermission InstallationRead = new(PluginInstallation, "read");
    public static readonly AccessPermission InstallationConfigure = new(PluginInstallation, "configure");
}