using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Identity.Application;

// the names of Identity in the graph of relations (ADR-0035, points 13 and 17-19); its policy:
// IdentityCompositionRoot.ConfigureAccessControl
public static class IdentityAccessControl
{
    public const string ModuleName = "identity";

    // the account (Id = the user id); its clients act for it
    public const string User = $"{ModuleName}.user";

    // a client, the caller of every request (the panel too)
    public const string Client = $"{ModuleName}.client";
}

public sealed class UserResource : IAccessResource
{
    public static string ResourceType => IdentityAccessControl.User;
}

public sealed record UserRelation : ResourceRelation<UserResource>
{
    // the panel client of the account: changes what the account may change
    public static readonly UserRelation MainPanel = new("main_panel");

    // every client of the account (the panel too): acts for it, sees what it sees
    public static readonly UserRelation AuthorizedClient = new("authorized_client");

    private UserRelation(string value) : base(value) { }
}

public sealed record UserPermission : ResourcePermission<UserResource>
{
    public static readonly UserPermission Read = new("read");
    public static readonly UserPermission ManageClients = new("manage_clients");
    public static readonly UserPermission ManageAccess = new(AccessCodes.ManageAccess);

    private UserPermission(string action) : base(action) { }
}

public sealed class ClientResource : IAccessResource
{
    public static string ResourceType => IdentityAccessControl.Client;
}

public sealed record ClientRelation : ResourceRelation<ClientResource>
{
    // every client acts as itself; whoever holds it on a client acts in its groups, runs and tools
    public static readonly ClientRelation Actor = new("actor");

    // the account the client belongs to: its panel controls the client
    public static readonly ClientRelation Owner = new("owner");

    private ClientRelation(string value) : base(value) { }
}

public sealed record ClientPermission : ResourcePermission<ClientResource>
{
    public static readonly ClientPermission Read = new("read");
    public static readonly ClientPermission ManageAccess = new(AccessCodes.ManageAccess);

    private ClientPermission(string action) : base(action) { }
}
