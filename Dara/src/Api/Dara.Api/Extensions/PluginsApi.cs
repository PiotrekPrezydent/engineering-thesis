using Dara.Api.Modules.Plugins;

namespace Dara.Api.Extensions;

// the http endpoints of the plugins module: storage servers, collections, plugins and their installations
public static class PluginsApi
{
    public static WebApplication MapPluginsApi(this WebApplication app)
    {
        app.MapStorageServerEndpoints();
        app.MapPluginCollectionsEndpoints();
        app.MapPluginsEndpoints();
        app.MapPluginInstallationsEndpoints();
        return app;
    }
}
