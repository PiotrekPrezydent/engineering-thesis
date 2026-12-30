namespace Dara.Modules.Identity.Domain.Clients.Kinds;

public enum ClientKind
{
    // can have plugins and runs their functions, e.g. the CLI on a computer
    PluginHost,
    // cannot have plugins: the panel of the account, the android app
    Basic
}
