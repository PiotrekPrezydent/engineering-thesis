using Dara.Contracts.Identity.Values;

namespace Dara.Clients.Sdk.Configuration;

// where the client talks to and where its instance keeps its files (state.json, plugins/, plugin-work/ and more);
// tests give the address of a host on a random port and a temporary folder
public sealed record DaraClientOptions(Uri ServerUrl, string DataFolder)
{
    public const string DefaultInstance = "default";
    public static readonly Uri DefaultServerUrl = new("http://127.0.0.1:5273");

    // the kind (one of ClientKinds), the app type (Pc, Phone, Tablet, Watch or Other) and the name a new client
    // registers with; the panel renames it
    public string Kind { get; init; } = ClientKinds.PluginHost;
    public string AppType { get; init; } = "Pc";
    public string? Name { get; init; }

    // where a PluginHost runs its plugins: in the process of the app or in one console process per installation
    public PluginExecutionMode PluginExecution { get; init; } = PluginExecutionMode.InProcess;

    // how long a method of a plugin may run before it is cancelled and its call fails; below the limit of the server (5
    // minutes from the creation of the call), which takes no answer after it
    public TimeSpan ToolCallTimeout { get; init; } = TimeSpan.FromSeconds(285);

    // the executable and its first arguments that start the plugin process, for an app that does not start from its own
    // executable; without it the SDK starts the executable of the app (with the .dll of the app under dotnet)
    public IReadOnlyList<string>? PluginProcessCommand { get; init; }

    // http:// to another computer sends the tokens and the files of the plugins as plain text: anyone on the way can take
    // over the session or replace a plugin with code of their own. DaraClient refuses such a ServerUrl unless the app
    // says here that it accepts this (a closed test network)
    public bool AllowInsecureHttp { get; init; }

    // https, or http that does not leave this computer
    public static bool IsSecure(Uri serverUrl)
    {
        return serverUrl.Scheme == Uri.UriSchemeHttps || serverUrl.IsLoopback;
    }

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
