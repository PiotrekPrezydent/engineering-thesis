namespace Dara.Contracts.Plugins.Routes;

// the file of a release by its sha-256, only for a client with an installation of this release
public static class PluginFileRoutes
{
    public const string Prefix = "/plugin-files";

    // 64 hex characters, any other text is no route (404)
    public const string FileTemplate = "/{hash:regex(^[0-9a-fA-F]{{64}}$)}";
    public static string File(string hash) => $"{Prefix}/{Uri.EscapeDataString(hash)}";
}
