using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Plugins.Seeding;

namespace Dara.Api.Modules.Plugins;

// what the host adds for the plugins module; its http endpoints are in PluginsEndpoints.cs, its hub notifications
// in Notifications/ (registered by the scan of the assembly), among them the switching on of seeded installations
public static class PluginsApi
{
    public static void AddPluginsApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddSeedType<PluginCollection, PluginCollectionSeedHandler>();
        builder.Services.AddSeedType<Plugin, PluginSeedHandler>();
        builder.Services.AddSeedType<PluginVariable, PluginVariableSeedHandler>();
        builder.Services.AddSeedType<PluginInstallation, PluginInstallationSeedHandler>();
        builder.Services.AddSingleton<SeededInstallations>();
        builder.Services.Configure<PluginUploadOptions>(builder.Configuration.GetSection(PluginUploadOptions.Section));
        builder.Services.AddTransient<IStartupFilter, PluginUploadGuardStartupFilter>();
    }

    public static void MapPluginsApi(this WebApplication app)
    {
        app.MapPluginsEndpoints();
    }
}
