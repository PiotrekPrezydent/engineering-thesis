using System.Net;
using System.Net.Sockets;
using Dara.BuildingBlocks.Application.Outbound;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Outbound;

// the only way of a module to an address an account gave: the policy is asked with the addresses the connection will use,
// so a name that changes its address after it was saved, or between the check and the connection, gains nothing
public sealed class OutboundHttpHandlerFactory
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(2);

    private readonly OutboundAddressPolicy _policy;
    private readonly ILogger<OutboundHttpHandlerFactory> _logger;

    public OutboundHttpHandlerFactory(OutboundAddressPolicy policy, ILogger<OutboundHttpHandlerFactory> logger)
    {
        _policy = policy;
        _logger = logger;
    }

    public SocketsHttpHandler Create()
    {
        return new SocketsHttpHandler
        {
            ConnectCallback = ConnectAsync,
            ConnectTimeout = ConnectTimeout,
            // a kept connection is not checked again, so it does not live long
            PooledConnectionLifetime = ConnectionLifetime,
            // a redirect is the answer, nobody follows it
            AllowAutoRedirect = false,
            // behind a proxy the check would see the address of the proxy
            UseProxy = false,
            UseCookies = false
        };
    }

    // a refusal ends like any other failed connection, only the log tells them apart
    private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var port = context.DnsEndPoint.Port;

        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        if (_policy.FindRefused(host, port, addresses) is { } refused)
        {
            _logger.LogWarning("CONNECTION TO {Host}:{Port} REFUSED, {Address} IS NOT PUBLIC AND NOT ALLOWED", host, port, refused);
            throw new OutboundAddressRefusedException();
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            // the checked addresses, not the name
            await socket.ConnectAsync(addresses, port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
