using System.Net;
using System.Net.Sockets;

namespace Dara.BuildingBlocks.Infrastructure.Outbound;

// which ip addresses belong to the public internet; everything else is this computer, its network, the services of a cloud
// next to it or a range nobody should answer from
public static class PublicAddresses
{
    private static readonly IPNetwork[] RefusedV4 =
    [
        IPNetwork.Parse("0.0.0.0/8"), // this network, 0.0.0.0 connects to the own computer
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("100.64.0.0/10"), // behind the nat of a provider
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("168.63.129.16/32"), // services of azure for its machines
        IPNetwork.Parse("169.254.0.0/16"), // link local, metadata of clouds
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("192.0.2.0/24"), // documentation
        IPNetwork.Parse("192.88.99.0/24"), // 6to4 relays
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("198.18.0.0/15"), // benchmarks
        IPNetwork.Parse("198.51.100.0/24"), // documentation
        IPNetwork.Parse("203.0.113.0/24"), // documentation
        IPNetwork.Parse("224.0.0.0/4"), // multicast
        IPNetwork.Parse("240.0.0.0/4") // reserved and broadcast
    ];

    // the other way round than ipv4: only the assigned global range is public, so loopback, link local, unique local,
    // multicast and nat64 fall out by themselves
    private static readonly IPNetwork GlobalV6 = IPNetwork.Parse("2000::/3");

    private static readonly IPNetwork[] RefusedV6 =
    [
        IPNetwork.Parse("2001::/23"), // protocol assignments, teredo
        IPNetwork.Parse("2001:db8::/32"), // documentation
        IPNetwork.Parse("2002::/16"), // 6to4, carries an ipv4 address
        IPNetwork.Parse("3fff::/20") // documentation
    ];

    public static bool Contains(IPAddress address)
    {
        // ::ffff:127.0.0.1 is 127.0.0.1
        var plain = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

        return plain.AddressFamily switch
        {
            AddressFamily.InterNetwork => !RefusedV4.Any(n => n.Contains(plain)),
            AddressFamily.InterNetworkV6 => GlobalV6.Contains(plain) && !RefusedV6.Any(n => n.Contains(plain)),
            _ => false
        };
    }
}
