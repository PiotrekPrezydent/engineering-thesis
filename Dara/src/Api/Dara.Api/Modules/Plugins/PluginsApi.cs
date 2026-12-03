namespace Dara.Api.Modules.Plugins;

// what the host adds for the plugins module; its http endpoints are in PluginsEndpoints.cs, its hub notifications
// in Notifications/ (registered by the scan of the assembly)
public static class PluginsApi
{
    public static void AddPluginsApi(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<PluginUploadOptions>(builder.Configuration.GetSection(PluginUploadOptions.Section));
        builder.Services.AddTransient<IStartupFilter, PluginUploadGuardStartupFilter>();
    }

    public static void MapPluginsApi(this WebApplication app)
    {
        app.MapPluginsEndpoints();
    }
}
