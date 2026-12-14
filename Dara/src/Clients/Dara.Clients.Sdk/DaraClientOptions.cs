using Dara.Contracts.Identity.Values;

namespace Dara.Clients.Sdk;

// where the client talks to and where its instance keeps its files (state.json, plugins/); tests give the address of a
// host on a random port and a temporary folder
public sealed record DaraClientOptions(Uri ServerUrl, string DataFolder)
{
    public const string DefaultInstance = "default";
    public static readonly Uri DefaultServerUrl = new("http://127.0.0.1:5273");

    // the kind, the device type and the name a new client registers with; the panel renames it
    public string ClientKind { get; init; } = ClientKinds.PluginHost;
    public string ClientDeviceType { get; init; } = "Pc";
    public string? ClientName { get; init; }

    // %LOCALAPPDATA%/Dara/<instance>: one folder per instance, so two clients run on one computer
    public static DaraClientOptions ForInstance(string instance, Uri? serverUrl = null)
    {
        return new DaraClientOptions(serverUrl ?? DefaultServerUrl, InstanceFolder(instance));
    }

    public static string InstanceFolder(string instance)
    {
        if (!IsValidInstanceName(instance))
            throw new ArgumentException("an instance name has 1 to 64 letters, digits, - or _", nameof(instance));

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dara", instance);
    }

    // a name is a folder name, so no separators, dots or spaces
    public static bool IsValidInstanceName(string instance)
    {
        return instance.Length is > 0 and <= 64 && instance.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    }
}
