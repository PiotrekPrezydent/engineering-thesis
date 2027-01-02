namespace Dara.Clients.Desktop.Device;

// which screen the window shows
public enum DeviceState
{
    Starting,
    // no session: the window asks for the server and a code
    SignedOut,
    SignedIn,
    // another program works in the data folder of this device
    InstanceInUse
}
