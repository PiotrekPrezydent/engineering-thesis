using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Plugins.Integration;

namespace Dara.Modules.Plugins.Application;

// the names of Plugins in the graph of relations; its policy: PluginsCompositionRoot.ConfigureAccessControl. The
// hierarchy goes through parent: a storage server holds collections, a collection holds plugins, and the rights of a
// parent flow to its children; an account is related to its resources (owner, editor, moderator, subscriber), a client
// to the plugins it added (subscriber) and to its installations (client)
public static class PluginsAccessControl
{
    public const string ModuleName = "plugins";

    public const string StorageServer = $"{ModuleName}.storage_server";
    public const string PluginCollection = $"{ModuleName}.plugin_collection";
    public const string Plugin = $"{ModuleName}.plugin";
    public const string PluginInstallation = PluginsAccess.PluginInstallation;
}

public sealed class StorageServerResource : IAccessResource
{
    public static string ResourceType => PluginsAccessControl.StorageServer;
}

public sealed record StorageServerRelation : ResourceRelation<StorageServerResource>
{
    // the account that registered the server
    public static readonly StorageServerRelation Owner = new("owner");

    // an account the owner lets keep and moderate collections on the server
    public static readonly StorageServerRelation Moderator = new("moderator");

    private StorageServerRelation(string value) : base(value) { }
}

public sealed record StorageServerPermission : ResourcePermission<StorageServerResource>
{
    public static readonly StorageServerPermission Read = new("read");
    public static readonly StorageServerPermission Store = new("store");

    // changes every collection on the server
    public static readonly StorageServerPermission Moderate = new("moderate");
    public static readonly StorageServerPermission Edit = new("edit");
    public static readonly StorageServerPermission ManageAccess = new(AccessCodes.ManageAccess);

    private StorageServerPermission(string action) : base(action) { }
}

public sealed class PluginCollectionResource : IAccessResource
{
    public static string ResourceType => PluginsAccessControl.PluginCollection;
}

public sealed record PluginCollectionRelation : ResourceRelation<PluginCollectionResource>
{
    // the account that created the collection
    public static readonly PluginCollectionRelation Owner = new("owner");

    // an account the owner lets add plugins
    public static readonly PluginCollectionRelation Editor = new("editor");

    // an account that subscribes the collection
    public static readonly PluginCollectionRelation Subscriber = new("subscriber");

    // the server the releases of the collection lie on
    public static readonly PluginCollectionRelation Parent = new("parent");

    private PluginCollectionRelation(string value) : base(value) { }
}

public sealed record PluginCollectionPermission : ResourcePermission<PluginCollectionResource>
{
    public static readonly PluginCollectionPermission Read = new("read");
    public static readonly PluginCollectionPermission AddPlugin = new("add_plugin");
    public static readonly PluginCollectionPermission Edit = new("edit");
    public static readonly PluginCollectionPermission ManageAccess = new(AccessCodes.ManageAccess);

    private PluginCollectionPermission(string action) : base(action) { }
}

public sealed class PluginResource : IAccessResource
{
    public static string ResourceType => PluginsAccessControl.Plugin;
}

public sealed record PluginRelation : ResourceRelation<PluginResource>
{
    // the account that added the plugin, whatever it may do in the collection
    public static readonly PluginRelation Owner = new("owner");

    // an account the owner lets edit and release the plugin
    public static readonly PluginRelation Editor = new("editor");

    // a client that added the plugin to its registry
    public static readonly PluginRelation Subscriber = new("subscriber");

    // the collection of the plugin
    public static readonly PluginRelation Parent = new("parent");

    private PluginRelation(string value) : base(value) { }
}

public sealed record PluginPermission : ResourcePermission<PluginResource>
{
    public static readonly PluginPermission Read = new("read");

    // details, descriptions of functions and parameters, bindings, variables, the auto-update policy
    public static readonly PluginPermission Edit = new("edit");
    public static readonly PluginPermission Release = new("release");
    public static readonly PluginPermission Remove = new("remove");
    public static readonly PluginPermission ManageAccess = new(AccessCodes.ManageAccess);

    private PluginPermission(string action) : base(action) { }
}

public sealed class PluginInstallationResource : IAccessResource
{
    public static string ResourceType => PluginsAccessControl.PluginInstallation;
}

public sealed record PluginInstallationRelation : ResourceRelation<PluginInstallationResource>
{
    // the client the plugin is installed on
    public static readonly PluginInstallationRelation Client = new("client");

    private PluginInstallationRelation(string value) : base(value) { }
}

public sealed record PluginInstallationPermission : ResourcePermission<PluginInstallationResource>
{
    public static readonly PluginInstallationPermission Read = new("read");

    // variables and functions of the installation
    public static readonly PluginInstallationPermission Configure = new("configure");

    private PluginInstallationPermission(string action) : base(action) { }
}
