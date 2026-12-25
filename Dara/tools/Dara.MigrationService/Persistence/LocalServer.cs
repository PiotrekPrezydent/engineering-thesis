using System.Net;

namespace Dara.MigrationService.Persistence;

// whether a data source of a connection string names a server of this machine: localhost, (localdb)\MSSQLLocalDB,
// tcp:127.0.0.1,1433, .\SQLEXPRESS, np:\\.\pipe\sql\query
public static class LocalServer
{
    private static readonly string[] Protocols = ["tcp:", "np:", "lpc:", "admin:"];
    private static readonly string[] Names = ["localhost", ".", "(local)", "(localdb)"];

    public static bool Is(string dataSource)
    {
        var host = HostOf(dataSource);
        return Names.Contains(host, StringComparer.OrdinalIgnoreCase)
            || host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
    }

    private static string HostOf(string dataSource)
    {
        var text = dataSource.Trim();
        var protocol = Protocols.FirstOrDefault(p => text.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        if (protocol is not null)
            text = text[protocol.Length..].TrimStart();

        // without the port, the instance and the name of a pipe
        return text.TrimStart('\\').Split(',', '\\')[0].Trim();
    }
}
