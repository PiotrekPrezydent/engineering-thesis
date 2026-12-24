using Dara.Api.Modules.Plugins.Endpoints;
using Dara.Api.Modules.Plugins.Uploads;
using Dara.Modules.Plugins.Application.Options;

namespace Dara.Api.Extensions;

// what the host adds for the plugins module: the limits of an upload and the http endpoints of storage servers,
// plugins, plugin files and installations
public static class PluginsApi
{
    public static WebApplicationBuilder AddPluginsApi(this WebApplicationBuilder builder)
    {
        var maxFileBytes = (builder.Configuration.GetSection("Modules:Plugins").Get<PluginsOptions>() ?? new PluginsOptions()).MaxFileBytes;

        builder.Services.AddOptions<PluginUploadOptions>()
            .Bind(builder.Configuration.GetSection(PluginUploadOptions.Section))
            .Validate(o => o.MaxUploadBytes > 0, "Plugins:MaxUploadBytes must be positive")
            // a larger file would be stored and then refused at every download
            .Validate(o => o.MaxUploadBytes <= maxFileBytes, "Plugins:MaxUploadBytes must not exceed Modules:Plugins:MaxFileBytes")
            .ValidateOnStart();
        builder.Services.AddSingleton<AssemblyUploadReader>();

        return builder;
    }

    public static WebApplication MapPluginsApi(this WebApplication app)
    {
        app.MapStorageServerEndpoints();
        app.MapPluginEndpoints();
        app.MapPluginFileEndpoints();
        app.MapInstallationEndpoints();
        return app;
    }
}
