namespace Dara.Plugins.RoomComputer.Guards;

// hosts of the installation as text, for example "a.com,*.b.org,192.168.1.20": *.b.org is any subdomain of b.org and
// * alone is any host; an empty text allows no host
internal sealed class HostAllowList
{
    private readonly List<string> _hosts;

    public HostAllowList(string hosts)
    {
        _hosts = hosts.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(host => host.ToLowerInvariant())
            .ToList();
    }

    // only http and https to an allowed host
    public void Check(Uri address)
    {
        if (!address.IsAbsoluteUri || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException($"{address} is not an http or https address");

        var host = address.Host.ToLowerInvariant();
        if (!_hosts.Any(allowed => Allows(allowed, host)))
            throw new InvalidOperationException($"the host {host} is not allowed on this device");
    }

    private static bool Allows(string allowed, string host)
    {
        return allowed == "*"
            || allowed == host
            || (allowed.StartsWith("*.", StringComparison.Ordinal) && host.EndsWith(allowed[1..], StringComparison.Ordinal));
    }
}
