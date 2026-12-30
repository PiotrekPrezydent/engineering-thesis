using Dara.Contracts.Http;

namespace Dara.Contracts.Plugins.Routes;

// plugins and their releases; a plugin and a release are uploaded as a form with PluginFormFields
public static class PluginRoutes
{
    public const string Prefix = "/plugins";

    // installable: the plugins the caller may install, each with IsInstalled
    public static string Plugins(Guid? serverId = null, bool installable = false) =>
        QueryString.Append(Prefix, ("serverId", serverId?.ToString()), ("installable", installable ? "true" : null));

    public const string PluginTemplate = "/{pluginId:guid}";
    public static string Plugin(Guid pluginId) => $"{Prefix}/{pluginId}";

    public const string ReleasesTemplate = PluginTemplate + "/releases";
    public static string Releases(Guid pluginId) => $"{Plugin(pluginId)}/releases";

    public const string DocumentationTemplate = PluginTemplate + "/documentation";
    public static string Documentation(Guid pluginId) => $"{Plugin(pluginId)}/documentation";
}
