using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Plugins.Application;

// the names of Plugins in the graph of relations (ADR-0035, points 14-19); its policy:
// PluginsCompositionRoot.ConfigureAccessControl
public static class PluginsAccessControl
{
    public const string ModuleName = "plugins";

    public const string StorageServer = $"{ModuleName}.storage_server";
    public const string PluginCollection = $"{ModuleName}.plugin_collection";
    public const string Plugin = $"{ModuleName}.plugin";
    public const string PluginInstallation = $"{ModuleName}.plugin_installation";

    // the account (the panel changes what it may change, every client of it reads what it reads) and the client of
    // Identity (whoever acts as it)
    public const string IdentityUser = "identity.user";
    public const string UserMainPanel = "main_panel";
    public const string UserAuthorizedClient = "authorized_client";
    public const string IdentityClient = "identity.client";
    public const string ClientActor = "actor";
}

// the ladder of the resources of an account and of a client (ADR-0035, point 14): an owner is an admin, an admin is
// authorized, an authorized one is a viewer
public sealed class StorageServerResource : IAccessResource
{
    public static string ResourceType => PluginsAccessControl.StorageServer;
}

public sealed record StorageServerRelation : ResourceRelation<StorageServerResource>
{
    public static readonly StorageServerRelation Owner = new("owner");
    public static readonly StorageServerRelation Admin = new("admin");

    // may keep its collections on the server
    public static readonly StorageServerRelation Authorized = new("authorized");
    public static readonly StorageServerRelation Viewer = new("viewer");

    private StorageServerRelation(string value) : base(value) { }
}

public sealed record StorageServerPermission : ResourcePermission<StorageServerResource>
{
    public static readonly StorageServerPermission Read = new("read");
    public static readonly StorageServerPermission Store = new("store");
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
    public static readonly PluginCollectionRelation Owner = new("owner");
    public static readonly PluginCollectionRelation Admin = new("admin");

    // may add plugins to the collection
    public static readonly PluginCollectionRelation Authorized = new("authorized");
    public static readonly PluginCollectionRelation Viewer = new("viewer");

    // an account that subscribes the collection, with all its clients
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
    public static readonly PluginRelation Owner = new("owner");
    public static readonly PluginRelation Admin = new("admin");

    // edits and releases the plugin
    public static readonly PluginRelation Authorized = new("authorized");
    public static readonly PluginRelation Viewer = new("viewer");

    // a client that added the plugin to its registry
    public static readonly PluginRelation Subscriber = new("subscriber");

    // an installation of the plugin on a client
    public static readonly PluginRelation Subscription = new("subscription");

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
    public static readonly PluginInstallationRelation Owner = new("owner");

    // configures the installation (variables, functions)
    public static readonly PluginInstallationRelation Authorized = new("authorized");
    public static readonly PluginInstallationRelation Viewer = new("viewer");

    private PluginInstallationRelation(string value) : base(value) { }
}

public sealed record PluginInstallationPermission : ResourcePermission<PluginInstallationResource>
{
    public static readonly PluginInstallationPermission Read = new("read");
    public static readonly PluginInstallationPermission Configure = new("configure");
    public static readonly PluginInstallationPermission ManageAccess = new(AccessCodes.ManageAccess);

    private PluginInstallationPermission(string action) : base(action) { }
}
