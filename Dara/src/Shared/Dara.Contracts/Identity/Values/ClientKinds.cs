namespace Dara.Contracts.Identity.Values;

public static class ClientKinds
{
    // installs plugins and runs tool calls
    public const string PluginHost = "PluginHost";
    // only uses the api, e.g. the panel
    public const string Basic = "Basic";
}
