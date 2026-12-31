using System.Net;
using System.Net.NetworkInformation;
using Dara.BuildingBlocks.Application.Outbound;

namespace Dara.BuildingBlocks.Infrastructure.Outbound;

// public addresses are open to everyone, any other one only with the host:port the operator allowed
public sealed class OutboundAddressPolicy : IOutboundAddressPolicy
{
    private const string Localhost = "localhost";

    private readonly OutboundOptions _options;
    private readonly Func<IEnumerable<IPAddress>> _ownAddresses;

    // ownAddresses gives the addresses of this computer
    public OutboundAddressPolicy(OutboundOptions options, Func<IEnumerable<IPAddress>>? ownAddresses = null)
    {
        _options = options;
        _ownAddresses = ownAddresses ?? ReadOwnAddresses;
    }

    public bool MayBeSaved(Uri address)
    {
        // the idn form, because digits of other alphabets turn into an ip only there
        if (_options.Allows(address.IdnHost, address.Port))
            return true;

        var host = OutboundHost.Normalize(address.IdnHost);
        if (IPAddress.TryParse(host, out var ip))
            return PublicAddresses.Contains(ip);

        return host.Length > 0 && host != Localhost && !host.EndsWith($".{Localhost}", StringComparison.Ordinal);
    }

    public void EnsureMayBeSaved(Uri address)
    {
        if (!MayBeSaved(address))
            throw new OutboundAddressRefusedException();
    }

    // the first address of the host a connection must not go to, null when all of them are fine. One wrong address
    // refuses the host, otherwise a name could mix a public address with a private one
    public IPAddress? FindRefused(string host, int port, IReadOnlyCollection<IPAddress> addresses)
    {
        if (_options.Allows(host, port))
            return null;

        // a public address of this computer leads to its own services too
        var own = _ownAddresses().Select(Plain).ToHashSet();
        return addresses.FirstOrDefault(a => !PublicAddresses.Contains(a) || own.Contains(Plain(a)));
    }

    private static IEnumerable<IPAddress> ReadOwnAddresses()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(i => i.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address);
    }

    // without the scope of an ipv6 address, which a name never brings
    private static IPAddress Plain(IPAddress address)
    {
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : new IPAddress(address.GetAddressBytes());
    }
}
