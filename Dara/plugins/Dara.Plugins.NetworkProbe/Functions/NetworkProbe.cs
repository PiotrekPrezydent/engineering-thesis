using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Dara.Plugins.NetworkProbe.Guards;
using Dara.Plugins.NetworkProbe.Http;

namespace Dara.Plugins.NetworkProbe.Functions;

// sample plugin: network checks (ping, port, name, web address) of hosts the device allows. The allowed hosts and the
// time limit of one try are hidden limits of the installation; a host is checked against the list before anything is sent
public partial class NetworkProbe
{
    private const int MinTimeoutMilliseconds = 100;
    private const int PauseBetweenPingsMilliseconds = 200;
    private const int MaxPageKilobytes = 64;

    public async Task<string> Ping(
        [StringLength(253)] string host,
        [Range(1, 5)] int count = 3,
        string allowedHosts = "localhost",
        int timeoutMilliseconds = 2000,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 5);
        var (name, timeout) = Prepare(host, allowedHosts, timeoutMilliseconds);
        var lines = new List<string>();
        var replies = 0;
        long total = 0;
        try
        {
            using var ping = new Ping();
            for (var attempt = 0; attempt < count; attempt++)
            {
                if (attempt > 0)
                    await Task.Delay(PauseBetweenPingsMilliseconds, cancellationToken);

                var reply = await ping.SendPingAsync(name, timeout, null, null, cancellationToken);
                if (reply.Status == IPStatus.Success)
                {
                    replies++;
                    total += reply.RoundtripTime;
                    Show(lines, $"reply from {reply.Address} in {reply.RoundtripTime} ms");
                }
                else
                {
                    Show(lines, $"no reply ({reply.Status})");
                }
            }
        }
        catch (PingException e)
        {
            Show(lines, $"cannot ping {name}: {e.InnerException?.Message ?? e.Message}");
            return string.Join('\n', lines);
        }

        var average = replies == 0 ? "no average" : $"average {(total / (double)replies).ToString("0.#", CultureInfo.InvariantCulture)} ms";
        Show(lines, $"{replies} of {count} replies, {average}");
        return string.Join('\n', lines);
    }

    public async Task<bool> CheckPort(
        [StringLength(253)] string host,
        [Range(1, 65535)] int port,
        string allowedHosts = "localhost",
        int timeoutMilliseconds = 2000,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
        var (name, timeout) = Prepare(host, allowedHosts, timeoutMilliseconds);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        var clock = Stopwatch.StartNew();
        try
        {
            var addresses = (await Dns.GetHostAddressesAsync(name, limit.Token))
                .OrderBy(candidate => candidate.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
                .ToList();
            SocketException? last = null;
            foreach (var candidate in addresses)
            {
                try
                {
                    using var client = new TcpClient(candidate.AddressFamily);
                    await client.ConnectAsync(candidate, port, limit.Token);
                    Console.WriteLine($"{name}:{port} accepts connections ({clock.ElapsedMilliseconds} ms)");
                    return true;
                }
                catch (SocketException e)
                {
                    last = e;
                }
            }

            throw last ?? new SocketException((int)SocketError.HostNotFound);
        }
        catch (SocketException e)
        {
            Console.WriteLine($"{name}:{port} refused ({e.SocketErrorCode})");
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            Console.WriteLine($"{name}:{port} did not answer within {timeout.TotalMilliseconds:0} ms");
            return false;
        }
    }

    public async Task<string> ResolveHost(
        [StringLength(253)] string host,
        string allowedHosts = "localhost",
        int timeoutMilliseconds = 2000,
        CancellationToken cancellationToken = default)
    {
        var (name, timeout) = Prepare(host, allowedHosts, timeoutMilliseconds);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(name, limit.Token);
        }
        catch (SocketException)
        {
            var none = $"{name} does not resolve";
            Console.WriteLine(none);
            return none;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{name} did not resolve within {timeout.TotalMilliseconds:0} ms");
        }

        var lines = addresses
            .OrderBy(address => address.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
            .Select(address => address.ToString())
            .Distinct()
            .ToList();
        if (lines.Count == 0)
            lines.Add($"{name} does not resolve");

        foreach (var line in lines)
            Console.WriteLine(line);

        return string.Join('\n', lines);
    }

    public async Task<string> CheckWebsite(
        Uri address,
        string allowedHosts = "localhost",
        int timeoutMilliseconds = 2000,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutMilliseconds, MinTimeoutMilliseconds);
        if (!address.IsAbsoluteUri || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("the address must be an absolute http or https address", nameof(address));

        var allowList = new HostAllowList(allowedHosts);
        allowList.Check(address);
        var shown = address.GetLeftPart(UriPartial.Path);
        var clock = Stopwatch.StartNew();
        string line;
        try
        {
            var page = await PluginHttp.GetLimitedStringAsync(
                address, allowList, MaxPageKilobytes, TimeSpan.FromMilliseconds(timeoutMilliseconds), cancellationToken);
            var moved = page.Address.GetLeftPart(UriPartial.Path) == shown ? "" : $", address {page.Address.GetLeftPart(UriPartial.Path)}";
            line = $"{(int)page.Status} {Words(page.Status.ToString())} in {clock.ElapsedMilliseconds} ms{moved}";
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            line = $"{(int)status} {Words(status.ToString())} in {clock.ElapsedMilliseconds} ms";
        }
        catch (TimeoutException)
        {
            throw new TimeoutException($"{address.Host} did not answer within {timeoutMilliseconds} ms");
        }

        Console.WriteLine($"{shown}: {line}");
        return line;
    }

    // a trimmed host name or address of the model, allowed by the list, and the time limit
    private static (string Host, TimeSpan Timeout) Prepare(string host, string allowedHosts, int timeoutMilliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutMilliseconds, MinTimeoutMilliseconds);
        var name = (host ?? "").Trim();
        if (name.Length == 0 || Uri.CheckHostName(name) == UriHostNameType.Unknown)
            throw new ArgumentException("the host must be a host name or an IP address", nameof(host));

        new HostAllowList(allowedHosts).CheckHost(name);
        return (name, TimeSpan.FromMilliseconds(timeoutMilliseconds));
    }

    private static void Show(List<string> lines, string line)
    {
        Console.WriteLine(line);
        lines.Add(line);
    }

    // NotFound -> Not Found
    private static string Words(string name)
    {
        return CapitalLetter().Replace(name, " $1").Trim();
    }

    [GeneratedRegex("([A-Z])")]
    private static partial Regex CapitalLetter();
}
