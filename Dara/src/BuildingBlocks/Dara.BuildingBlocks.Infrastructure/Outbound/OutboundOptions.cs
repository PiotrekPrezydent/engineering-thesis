using System.Collections.Frozen;
using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Dara.BuildingBlocks.Infrastructure.Outbound;

// the private hosts one module may talk to although they are not public, each as host:port; the operator of the server
// writes them in the configuration, no account can
public sealed class OutboundOptions
{
    public const string AllowedPrivateHostsKey = "AllowedPrivateHosts";

    private readonly FrozenSet<string> _allowed;

    private OutboundOptions(IEnumerable<string> allowed)
    {
        _allowed = allowed.ToFrozenSet(StringComparer.Ordinal);
    }

    public static OutboundOptions None { get; } = new([]);

    // a wrong entry stops the start of the host, the message names its key
    public static OutboundOptions Read(IConfigurationSection section)
    {
        return new OutboundOptions(section.GetSection(AllowedPrivateHostsKey).GetChildren()
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Value))
            .Select(entry => Parse(entry.Path, entry.Value!.Trim()))
            .ToList());
    }

    public bool Allows(string host, int port)
    {
        return _allowed.Contains(Key(host, port));
    }

    private static string Parse(string key, string entry)
    {
        // the port is always written, so an entry never opens more than one service of a host
        var colon = entry.LastIndexOf(':');
        if (colon > 0
            && int.TryParse(entry.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and <= 65535
            && Uri.TryCreate($"http://{entry}", UriKind.Absolute, out var uri)
            && uri.Port == port && uri.UserInfo.Length == 0 && uri.PathAndQuery == "/" && uri.Fragment.Length == 0)
        {
            return Key(uri.IdnHost, port);
        }

        throw new InvalidOperationException($"{key} must be host:port without a scheme or a path, for example localhost:5290");
    }

    private static string Key(string host, int port)
    {
        return $"{OutboundHost.Normalize(host)}|{port}";
    }
}
