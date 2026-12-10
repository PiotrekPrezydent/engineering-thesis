using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

public static class PluginsResources
{
    public static readonly Resource StorageServer = new("storage_server");
    public static readonly Resource Plugin = new("plugin");
    public static readonly Resource PluginInstallation = new("plugin_installation");

    // a client that may have plugins, only a subject; its id is the id of the client
    public static readonly Resource Subscriber = new("subscriber");
}
