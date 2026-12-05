using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Authorization.Application;

// the names of Authorization in the graph of relations; its policy: AuthorizationCompositionRoot.ConfigureAccessControl
public static class AuthorizationAccessControl
{
    public const string ModuleName = "authorization";

    // the server as a whole: one object, Server:main
    public const string Server = $"{ModuleName}.server";
    public const string ServerId = "main";
}

public sealed class ServerResource : IAccessResource
{
    public static string ResourceType => AuthorizationAccessControl.Server;
}

public sealed record ServerRelation : ResourceRelation<ServerResource>
{
    // the administrator of the server: a client the seed relates to the server
    public static readonly ServerRelation Admin = new("admin");

    private ServerRelation(string value) : base(value) { }
}

public sealed record ServerPermission : ResourcePermission<ServerResource>
{
    // grants and revokes every grantable relation of every object, without manage_access there
    public static readonly ServerPermission Administer = new("administer");

    private ServerPermission(string action) : base(action) { }
}