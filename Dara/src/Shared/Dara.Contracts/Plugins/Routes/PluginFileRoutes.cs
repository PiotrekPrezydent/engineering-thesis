namespace Dara.Contracts.Plugins.Routes;

// the file of a release by its sha-256, only for a client with an installation of this release
public static class PluginFileRoutes
{
    public const string Prefix = "/plugin-files";

    public const string FileTemplate = "/{hash}";
    public static string File(string hash) => $"{Prefix}/{Uri.EscapeDataString(hash)}";
}
