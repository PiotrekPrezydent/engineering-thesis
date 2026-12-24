namespace Dara.Contracts.Plugins.Routes;

// the file servers the caller may use, the default one included
public static class StorageServerRoutes
{
    public const string Prefix = "/storage-servers";

    public const string StorageServers = Prefix;

    public const string StorageServerTemplate = "/{serverId:guid}";
    public static string StorageServer(Guid serverId) => $"{Prefix}/{serverId}";

    public const string ScanTemplate = "/{serverId:guid}/scan";
    public static string Scan(Guid serverId) => $"{Prefix}/{serverId}/scan";
}
