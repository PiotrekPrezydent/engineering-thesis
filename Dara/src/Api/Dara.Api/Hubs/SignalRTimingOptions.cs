namespace Dara.Api.Hubs;

// section SignalR of appsettings.json: how often the server pings a client and how long it waits for a client that
// sends nothing; a broken client is offline after about ClientTimeoutInterval (the defaults of asp.net core are 15 s
// and 30 s). Each timeout is at least twice the keep-alive of the other side, checked at the start (HubExtensions)
public sealed class SignalRTimingOptions
{
    public const string Section = "SignalR";

    public TimeSpan KeepAliveInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan ClientTimeoutInterval { get; init; } = TimeSpan.FromSeconds(10);
}
