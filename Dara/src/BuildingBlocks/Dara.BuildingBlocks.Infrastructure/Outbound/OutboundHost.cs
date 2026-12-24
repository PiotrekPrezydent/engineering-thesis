using System.Net;

namespace Dara.BuildingBlocks.Infrastructure.Outbound;

// one spelling of a host, whichever way an address, an entry of the operator or a connection writes it
internal static class OutboundHost
{
    // lower case, no dot at the end, no brackets around an ipv6 address, an ip in its shortest form
    public static string Normalize(string host)
    {
        var name = host.Trim('[', ']').TrimEnd('.').ToLowerInvariant();
        return IPAddress.TryParse(name, out var address) ? address.ToString() : name;
    }
}
