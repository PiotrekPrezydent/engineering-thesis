using System.Net.Sockets;

namespace Dara.DevTools.Runtime.Readiness;

// a TCP connection to the host and port of an address: the readiness of Dara.Storage.Api (every request without
// X-Api-Key gets 401, so 200 is no sign) and the sign of a server started outside the tool
public static class TcpPortProbe
{
    public static async Task<bool> IsOpenAsync(Uri address, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            await client.ConnectAsync(address.Host, address.Port, timeout.Token);
            return true;
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException)
        {
            return false;
        }
    }
}
