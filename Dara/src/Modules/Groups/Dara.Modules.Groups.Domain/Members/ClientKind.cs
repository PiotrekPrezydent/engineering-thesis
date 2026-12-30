namespace Dara.Modules.Groups.Domain.Members;

// the module's own copy of the kind from identity
public enum ClientKind
{
    // can have plugins, so it can offer tools
    PluginHost,
    // takes part in groups without tools
    Basic
}
