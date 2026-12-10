using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

public static class PluginsRelations
{
    // the account of a server or a plugin
    public static readonly Relation Owner = new("owner");
    // an account the owner granted the access to
    public static readonly Relation Reader = new("reader");

    // the server of a plugin
    public static readonly Relation Parent = new("parent");

    // the client of an installation
    public static readonly Relation Subscriber = new("subscriber");
}
