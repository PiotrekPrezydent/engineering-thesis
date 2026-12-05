using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Identity.Integration;

namespace Dara.Modules.Identity.Application;

// the names of Identity in the graph of relations; its policy: IdentityCompositionRoot.ConfigureAccessControl; the
// names other modules use are in IdentityAccess (Integration)
public static class IdentityAccessControl
{
    public const string ModuleName = "identity";

    // the account (Id = the user id); its clients act for it
    public const string User = IdentityAccess.User;

    // a client, the caller of every request (the panel too)
    public const string Client = IdentityAccess.Client;
}

public sealed class UserResource : IAccessResource
{
    public static string ResourceType => IdentityAccessControl.User;
}

public sealed record UserRelation : ResourceRelation<UserResource>
{
    // the panel client of the account
    public static readonly UserRelation MainPanel = new("main_panel");

    // every client of the account (the panel too)
    public static readonly UserRelation AuthorizedClient = new("authorized_client");

    private UserRelation(string value) : base(value) { }
}

public sealed record UserPermission : ResourcePermission<UserResource>
{
    // what the account reads, every client of it reads
    public static readonly UserPermission Read = new("read");

    // what the account may change, its panel changes
    public static readonly UserPermission Manage = new("manage");

    private UserPermission(string action) : base(action) { }
}

public sealed class ClientResource : IAccessResource
{
    public static string ResourceType => IdentityAccessControl.Client;
}

public sealed record ClientRelation : ResourceRelation<ClientResource>
{
    // the account the client belongs to
    public static readonly ClientRelation Account = new("account");

    private ClientRelation(string value) : base(value) { }
}

public sealed record ClientPermission : ResourcePermission<ClientResource>
{
    public static readonly ClientPermission Read = new("read");

    // stands for the client: a tuple that names the client matches whoever holds this on it
    public static readonly ClientPermission ActAs = new("act_as");

    private ClientPermission(string action) : base(action) { }
}