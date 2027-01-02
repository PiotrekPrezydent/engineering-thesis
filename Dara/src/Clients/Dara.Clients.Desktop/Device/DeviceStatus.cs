namespace Dara.Clients.Desktop.Device;

// what the window knows about the device at one moment; a change is a new one, so a view never sees half of it
public sealed record DeviceStatus(DeviceState State, Uri ServerUrl)
{
    public ServerLink Link { get; init; } = ServerLink.Connecting;
    public DateTimeOffset? LastConnectedAt { get; init; }

    // from the server, so unknown until the first connection: the name of the device and the login of its account
    public string? Name { get; init; }
    public string? Login { get; init; }

    // why the window asks for a code again
    public string? Notice { get; init; }
}
