namespace Dara.Contracts.Hub;

// the hub takes the panel cookie or a client token, the token in the Authorization header or, from a browser that
// cannot set headers of a WebSocket, in the query
public static class HubSettings
{
    // the hub is at /app
    public const string Name = "app";

    public const string AccessTokenQuery = "access_token";
    // the same as the header ApiHeaders.ActAs: the connection also gets the notifications of this client
    public const string ActAsQuery = "actAs";

    // a client pings the server this often and gives it up after this long without a message; the server waits
    // twice its own keep-alive for a client (5 s and 10 s on both sides)
    public static readonly TimeSpan ClientKeepAliveInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan ClientServerTimeout = TimeSpan.FromSeconds(10);
}
