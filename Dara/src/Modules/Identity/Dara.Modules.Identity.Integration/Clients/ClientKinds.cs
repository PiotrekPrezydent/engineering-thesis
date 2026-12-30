namespace Dara.Modules.Identity.Integration.Clients;

// kinds of a client as text in the events, the same names as ClientKind of the domain
public static class ClientKinds
{
    // can have plugins and runs their functions
    public const string PluginHost = "PluginHost";
    // cannot have plugins, e.g. the panel of the account
    public const string Basic = "Basic";
}
