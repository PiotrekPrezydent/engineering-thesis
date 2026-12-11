namespace Dara.Api.Extensions;

// what the host adds for the plugins module: the limits of an upload and the http endpoints of storage servers,
// plugins, plugin files and installations
public static class PluginsApi
{
    public static WebApplicationBuilder AddPluginsApi(this WebApplicationBuilder builder)
    {
        return builder;
    }

    public static WebApplication MapPluginsApi(this WebApplication app)
    {
        return app;
    }
}
