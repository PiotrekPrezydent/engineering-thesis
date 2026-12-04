using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Authorization.Application;

// the names of Authorization in the graph of relations (ADR-0035, points 17-19); its policy:
// AuthorizationCompositionRoot.ConfigureAccessControl
public static class AuthorizationAccessControl
{
    public const string ModuleName = "authorization";

    // the server as a whole: a resource without entities, its roles are additional roles on every entity ("*")
    public const string Server = $"{ModuleName}.server";

    // the administrator of the server, the only role above all others; assigned by the seed on every entity ("*"),
    // nobody grants or revokes it through the api
    public const string ServerAdminRole = $"{Server}#admin";

    // grants and revokes every additional role and managed relation on every entity, above the rules of the types
    public const string AdministerPermission = $"{Server}:administer";
}

public sealed class ServerResource : IAccessResource
{
    public static string ResourceType => AuthorizationAccessControl.Server;
}

public sealed record ServerRelation : ResourceRelation<ServerResource>
{
    public static readonly ServerRelation Admin = new("admin");

    private ServerRelation(string value) : base(value) { }
}

public sealed record ServerPermission : ResourcePermission<ServerResource>
{
    public static readonly ServerPermission Administer = new("administer");

    private ServerPermission(string action) : base(action) { }
}
