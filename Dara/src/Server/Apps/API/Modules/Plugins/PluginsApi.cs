using Dara.Server.Apps.API.Common.Seeding;

namespace Dara.Server.Apps.API.Modules.Plugins;

// what the host adds for the plugins module; its http endpoints are in PluginsEndpoints.cs, its hub notifications
// in Notifications/ (registered by the scan of the assembly), among them the switching on of seeded installations
public static class PluginsApi
{
    public static void AddPluginsApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<ISeeder, PluginsSeeder>();
        builder.Services.AddSingleton<SeededInstallations>();
        builder.Services.Configure<PluginUploadOptions>(builder.Configuration.GetSection(PluginUploadOptions.Section));
        builder.Services.AddTransient<IStartupFilter, PluginUploadGuardStartupFilter>();
    }

    public static void MapPluginsApi(this WebApplication app)
    {
        app.MapPluginsEndpoints();
    }
}
