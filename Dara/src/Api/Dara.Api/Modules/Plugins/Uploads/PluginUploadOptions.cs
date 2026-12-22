namespace Dara.Api.Modules.Plugins.Uploads;

// section Plugins of appsettings.json: the largest .dll a plugin or a release may have; positive, checked at the start
// (PluginsApi)
public sealed class PluginUploadOptions
{
    public const string Section = "Plugins";

    public long MaxUploadBytes { get; init; } = 20 * 1024 * 1024;

    // the limit of the whole request on the route: the file and room for the documentation and the other fields
    public long MaxRequestBytes => MaxUploadBytes + 1024 * 1024;
}
